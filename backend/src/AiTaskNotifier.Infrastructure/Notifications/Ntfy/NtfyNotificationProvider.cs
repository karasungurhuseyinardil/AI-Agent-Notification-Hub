using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Infrastructure.Notifications.Ntfy;

/// <summary>
/// ntfy sağlayıcısı.
/// <para>
/// Başlık ve gövde UTF-8 emoji içerdiği için HTTP başlık tabanlı yayın yerine
/// JSON yayın uç noktası kullanılır; başlık alanında latin-1 kısıtı böylece devre dışı kalır.
/// </para>
/// </summary>
public sealed class NtfyNotificationProvider : INotificationProvider
{
    /// <summary>Bu sağlayıcının kullandığı adlandırılmış <see cref="HttpClient"/>.</summary>
    public const string HttpClientName = "ntfy";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<NtfyNotificationProvider> _logger;

    /// <summary>Yeni bir <see cref="NtfyNotificationProvider"/> oluşturur.</summary>
    /// <param name="httpClientFactory">HTTP istemci fabrikası.</param>
    /// <param name="logger">Günlükçü.</param>
    public NtfyNotificationProvider(IHttpClientFactory httpClientFactory, ILogger<NtfyNotificationProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public NotificationChannel Channel => NotificationChannel.Ntfy;

    /// <inheritdoc />
    public string DisplayName => "ntfy";

    /// <inheritdoc />
    public async Task<NotificationResult> SendAsync(
        NotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var settings = NtfySettings.Parse(message.SettingsJson);

        if (!settings.IsValid)
        {
            return NotificationResult.Permanent(
                "ntfy ayarları eksik. 'topic' zorunlu, 'server' geçerli bir adres olmalı.");
        }

        var payload = new NtfyPublishPayload
        {
            Topic = settings.Topic,
            Title = message.Title,
            Message = message.Body,
            // Düzleştirme açıkken bildirimin kendi önceliği yerine sabit seviye gider:
            // Android gölgesi kanal önemine göre kova sıraladığından farklı öncelikler
            // ters kronolojik sırayı bozuyor. Bkz. NtfySettings.DefaultFlattenPriority.
            Priority = (int)(settings.FlattenPriority ?? message.Priority),
            Tags = message.Tags.Count == 0 ? null : [.. message.Tags],
            Click = message.ClickUrl,
        };

        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);

            using var request = new HttpRequestMessage(HttpMethod.Post, settings.Server)
            {
                Content = JsonContent.Create(payload),
            };

            ApplyAuthentication(request, settings);

            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "ntfy bildirimi gönderildi: konu {Topic}, kayıt {NotificationId}.",
                    settings.Topic,
                    message.NotificationId);

                // ntfy mesaj kimliğini yanıt gövdesinde döner. Kimlik saklanmazsa bildirim
                // sonradan geri çekilemez; görev silinince telefondaki kopyası kalır.
                var published = await ReadPublishedIdAsync(response, cancellationToken).ConfigureAwait(false);

                return NotificationResult.Success(published);
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var error = $"ntfy HTTP {(int)response.StatusCode}: {Trim(body)}";

            return IsRetryable(response.StatusCode)
                ? NotificationResult.Transient(error)
                : NotificationResult.Permanent(error);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException exception)
        {
            // İptal belirteci tetiklenmediyse bu bir zaman aşımıdır.
            return NotificationResult.Transient($"ntfy zaman aşımı: {exception.Message}");
        }
        catch (HttpRequestException exception)
        {
            return NotificationResult.Transient($"ntfy ağ hatası: {exception.Message}");
        }
        catch (Exception exception) when (exception is FormatException or InvalidOperationException or UriFormatException)
        {
            return NotificationResult.Permanent($"ntfy yapılandırması geçersiz: {exception.Message}");
        }
    }

    /// <inheritdoc />
    public async Task<bool> RevokeAsync(
        string providerMessageId,
        string settingsJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerMessageId))
        {
            return false;
        }

        var settings = NtfySettings.Parse(settingsJson);
        if (!settings.IsValid)
        {
            return false;
        }

        // DELETE {server}/{topic}/{messageId} — ntfy abonelere message_delete olayı yayar,
        // uygulama da bildirimi listesinden düşürür.
        var url = $"{settings.Server.TrimEnd('/')}/{settings.Topic}/{Uri.EscapeDataString(providerMessageId)}";

        try
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);

            using var request = new HttpRequestMessage(HttpMethod.Delete, url);
            ApplyAuthentication(request, settings);

            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            _logger.LogDebug(
                "ntfy bildirimi geri çekilemedi: konu {Topic}, mesaj {MessageId}, HTTP {Status}.",
                settings.Topic,
                providerMessageId,
                (int)response.StatusCode);

            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            // Geri çekme en iyi çaba: sunucuya ulaşılamaması görev silmeyi engellememeli.
            _logger.LogDebug(
                exception,
                "ntfy geri çekme isteği başarısız: konu {Topic}, mesaj {MessageId}.",
                settings.Topic,
                providerMessageId);

            return false;
        }
    }

    /// <summary>
    /// Yayın yanıtından ntfy mesaj kimliğini çıkarır. Gövde beklenen biçimde değilse
    /// <see langword="null"/> döner — gönderim yine başarılıdır, yalnızca geri çekilemez.
    /// </summary>
    private static async Task<string?> ReadPublishedIdAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var published = await response.Content
                .ReadFromJsonAsync<NtfyPublishResponse>(cancellationToken)
                .ConfigureAwait(false);

            return string.IsNullOrWhiteSpace(published?.Id) ? null : published.Id;
        }
        catch (Exception exception) when (exception is JsonException or HttpRequestException or NotSupportedException)
        {
            return null;
        }
    }

    private static void ApplyAuthentication(HttpRequestMessage request, NtfySettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.Token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.Token);
            return;
        }

        if (!string.IsNullOrWhiteSpace(settings.Username))
        {
            var raw = $"{settings.Username}:{settings.Password}";
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", encoded);
        }
    }

    /// <summary>5xx ve 429 geçicidir; diğer 4xx yanıtları yapılandırma hatasıdır.</summary>
    private static bool IsRetryable(HttpStatusCode statusCode) =>
        (int)statusCode >= 500 || statusCode == HttpStatusCode.TooManyRequests;

    private static string Trim(string value)
    {
        var single = value.ReplaceLineEndings(" ").Trim();
        return single.Length <= 300 ? single : single[..300];
    }

    /// <summary>ntfy JSON yayın gövdesi.</summary>
    private sealed class NtfyPublishPayload
    {
        [JsonPropertyName("topic")]
        public required string Topic { get; init; }

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("message")]
        public string? Message { get; init; }

        [JsonPropertyName("priority")]
        public int Priority { get; init; }

        [JsonPropertyName("tags")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[]? Tags { get; init; }

        [JsonPropertyName("click")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Click { get; init; }
    }

    /// <summary>ntfy yayın yanıtının ilgilendiğimiz tek alanı.</summary>
    private sealed class NtfyPublishResponse
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }
    }
}
