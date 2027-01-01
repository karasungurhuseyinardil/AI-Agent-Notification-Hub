using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Infrastructure.Notifications.Fcm;

/// <summary>
/// Kendi mobil uygulamamıza Firebase Cloud Messaging (HTTP v1) üzerinden bildirim gönderir.
/// Her telefon ayrı bir kanal kaydıdır; cihaz belirteci kanalın ayarında durur.
/// </summary>
public sealed class FcmNotificationProvider : INotificationProvider, IDisposable
{
    /// <summary>Bu sağlayıcının kullandığı adlandırılmış <see cref="HttpClient"/>.</summary>
    public const string HttpClientName = "fcm";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly FcmCredentials _credentials;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<FcmNotificationProvider> _logger;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    private string? _accessToken;
    private DateTimeOffset _accessTokenExpiresAt;

    /// <summary>Yeni bir <see cref="FcmNotificationProvider"/> oluşturur.</summary>
    /// <param name="httpClientFactory">HTTP istemci fabrikası.</param>
    /// <param name="credentials">Servis hesabı.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public FcmNotificationProvider(
        IHttpClientFactory httpClientFactory,
        FcmCredentials credentials,
        IDateTimeProvider clock,
        ILogger<FcmNotificationProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _credentials = credentials;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    public NotificationChannel Channel => NotificationChannel.MobileApp;

    /// <inheritdoc />
    public string DisplayName => "Mobil uygulama";

    /// <inheritdoc />
    public async Task<NotificationResult> SendAsync(
        NotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (!_credentials.IsConfigured)
        {
            return NotificationResult.Permanent("Sunucuda Firebase (Notifications:Fcm) yapılandırılmamış.");
        }

        if (!JsonDictionary.Deserialize(message.SettingsJson).TryGetValue(DeviceSettings.Token, out var deviceToken)
            || string.IsNullOrWhiteSpace(deviceToken))
        {
            return NotificationResult.Permanent("Cihaz belirteci eksik; uygulamadan yeniden giriş yapın.");
        }

        try
        {
            var accessToken = await GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(_credentials.ProjectId!)}/messages:send")
            {
                Content = JsonContent.Create(BuildPayload(message, deviceToken)),
            };

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await _httpClientFactory
                .CreateClient(HttpClientName)
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Mobil bildirim gönderildi: {NotificationId}.", message.NotificationId);
                return NotificationResult.Success(ReadName(body));
            }

            return ToFailure(response.StatusCode, body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return NotificationResult.Transient($"FCM ağ hatası: {exception.Message}");
        }
    }

    /// <inheritdoc />
    public void Dispose() => _tokenLock.Dispose();

    private NotificationResult ToFailure(HttpStatusCode statusCode, string body)
    {
        var error = $"FCM HTTP {(int)statusCode}: {Trim(body)}";

        // Uygulama telefondan kaldırılmış ya da belirteç yenilenmiş: bu hedef bir daha
        // geçerli olmayacak, kanal kapatılmalı.
        if (statusCode == HttpStatusCode.NotFound && body.Contains("UNREGISTERED", StringComparison.Ordinal))
        {
            return NotificationResult.Gone(error);
        }

        if (statusCode == HttpStatusCode.Unauthorized)
        {
            _accessToken = null;
            return NotificationResult.Transient(error);
        }

        return (int)statusCode >= 500 || statusCode == HttpStatusCode.TooManyRequests
            ? NotificationResult.Transient(error)
            : NotificationResult.Permanent(error);
    }

    private static object BuildPayload(NotificationMessage message, string deviceToken)
    {
        var important = message.Priority >= NotificationPriority.Default;

        var data = new Dictionary<string, string> { ["notificationId"] = message.NotificationId.ToString() };

        if (message.TaskRunId is { } taskRunId)
        {
            data["taskRunId"] = taskRunId.ToString();
        }

        // Aynı görevin yeni bildirimi eskisinin yerine geçer: "başladı" ile "tamamlandı" çekmecede
        // yan yana birikmez. collapse_key aynı kuralı telefon çevrimdışıyken Google tarafında
        // uygular; yoksa geciken "başladı", sonradan gelip "tamamlandı"yı ezerdi.
        var slot = (message.TaskRunId ?? message.NotificationId).ToString();

        return new
        {
            message = new
            {
                // Firebase "token" alanını kullanımdan kaldırıyor; uygulama da kurulum kimliğiyle kaydoluyor.
                fid = deviceToken,
                notification = new { title = message.Title, body = message.Body },
                data,
                android = new
                {
                    priority = important ? "high" : "normal",
                    collapse_key = slot,
                    notification = new
                    {
                        tag = slot,
                        // Uygulama açılışta bu iki kanalı oluşturuyor (mobile/lib/push/push_messaging.dart).
                        channel_id = important ? "atn_tasks" : "atn_quiet",
                    },
                },
                apns = new { payload = new { aps = new { sound = "default" } } },
            },
        };
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        await _tokenLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var now = _clock.UtcNow;

            if (_accessToken is { } cached && now < _accessTokenExpiresAt)
            {
                return cached;
            }

            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = _credentials.CreateAssertion(now),
            });

            using var response = await _httpClientFactory
                .CreateClient(HttpClientName)
                .PostAsync(_credentials.TokenUri, content, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                // Yanıt gövdesi yazılmaz: reddedilen isteğin ayrıntısını taşıyabilir.
                throw new HttpRequestException($"Google erişim belirteci alınamadı (HTTP {(int)response.StatusCode}).");
            }

            using var document = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

            var root = document.RootElement;
            var token = root.GetProperty("access_token").GetString()!;
            var lifetime = root.TryGetProperty("expires_in", out var seconds) ? seconds.GetInt32() : 3600;

            _accessToken = token;
            _accessTokenExpiresAt = now.AddSeconds(Math.Max(0, lifetime - 60));

            return token;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private static string? ReadName(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("name", out var name) ? name.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Trim(string value)
    {
        var single = value.ReplaceLineEndings(" ").Trim();
        return single.Length <= 300 ? single : single[..300];
    }
}
