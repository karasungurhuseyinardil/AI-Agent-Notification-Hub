using System.Net.Http.Json;
using System.Text.Json.Serialization;
using AiTaskNotifier.Application.Abstractions.Email;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Email;

/// <summary>
/// Brevo'nun HTTPS API'si üzerinden gönderim yapar.
/// </summary>
/// <remarks>
/// SMTP yerine bu yolun bulunma sebebi ağ kısıtı: yönetilen barındırma platformlarının
/// çoğu — Render'ın ücretsiz katmanı dâhil — giden 25/465/587 portlarını kapatıyor.
/// Kapalı portta bağlantı reddedilmiyor, yanıtsız kalıyor; zaman aşımı dolana kadar
/// istek asılı duruyor ve kullanıcı paneli donmuş sanıyor.
/// </remarks>
public sealed class BrevoEmailSender : IEmailSender
{
    /// <summary>Adlandırılmış HTTP istemcisi.</summary>
    public const string HttpClientName = "brevo";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<EmailOptions> _options;
    private readonly ILogger<BrevoEmailSender> _logger;

    /// <summary>Yeni bir <see cref="BrevoEmailSender"/> oluşturur.</summary>
    /// <param name="httpClientFactory">HTTP istemci fabrikası.</param>
    /// <param name="options">E-posta ayarları.</param>
    /// <param name="logger">Günlükçü.</param>
    public BrevoEmailSender(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<EmailOptions> options,
        ILogger<BrevoEmailSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsConfigured => _options.CurrentValue.IsConfigured;

    /// <inheritdoc />
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var settings = _options.CurrentValue;

        if (!settings.IsConfigured || !settings.UsesApi)
        {
            throw new InvalidOperationException(
                "Brevo API gönderimi yapılandırılmamış. Email:ApiKey, Email:FromAddress ve Email:AppBaseUrl gerekli.");
        }

        var payload = new BrevoRequest(
            new BrevoContact(settings.FromName, settings.FromAddress!),
            [new BrevoContact(null, message.ToAddress)],
            message.Subject,
            message.TextBody,
            message.HtmlBody);

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        client.Timeout = TimeSpan.FromSeconds(Math.Max(5, settings.TimeoutSeconds));

        using var request = new HttpRequestMessage(HttpMethod.Post, settings.ApiUrl);
        request.Headers.Add("api-key", settings.ApiKey);
        request.Headers.Add("accept", "application/json");
        request.Content = JsonContent.Create(payload);

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            // Gövde hatayı açıklıyor (doğrulanmamış gönderen, kota, geçersiz anahtar);
            // günlüğe alınmazsa sorun "e-posta gitmedi"den ibaret kalır.
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            throw new InvalidOperationException(
                $"Brevo gönderimi başarısız ({(int)response.StatusCode}): {body}");
        }

        // Konu ve alıcı günlüğe girer, gövde girmez: sıfırlama belirteci gövdededir.
        _logger.LogInformation("E-posta gönderildi: {Subject} -> {Recipient}", message.Subject, message.ToAddress);
    }

    private sealed record BrevoRequest(
        [property: JsonPropertyName("sender")] BrevoContact Sender,
        [property: JsonPropertyName("to")] IReadOnlyList<BrevoContact> To,
        [property: JsonPropertyName("subject")] string Subject,
        [property: JsonPropertyName("textContent")] string TextContent,
        [property: JsonPropertyName("htmlContent")] string? HtmlContent);

    private sealed record BrevoContact(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("email")] string Email);
}
