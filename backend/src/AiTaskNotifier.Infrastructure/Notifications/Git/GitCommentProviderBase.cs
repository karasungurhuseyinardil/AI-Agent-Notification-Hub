using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Infrastructure.Notifications.Git;

/// <summary>
/// GitHub ve GitLab yorum sağlayıcılarının ortak iskeleti.
/// </summary>
/// <remarks>
/// İki servisin farkı yalnızca adres biçimi, kimlik başlığı ve gövde alan adı; akış (hedefi
/// çöz, gövdeyi kur, gönder, hatayı sınıflandır) aynı. Ortak kısım burada duruyor ki iki
/// sağlayıcı zamanla birbirinden ayrı davranmasın.
/// </remarks>
public abstract class GitCommentProviderBase : INotificationProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;

    /// <summary>Yeni bir sağlayıcı oluşturur.</summary>
    /// <param name="httpClientFactory">HTTP istemci fabrikası.</param>
    /// <param name="logger">Günlükçü.</param>
    protected GitCommentProviderBase(IHttpClientFactory httpClientFactory, ILogger logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public abstract NotificationChannel Channel { get; }

    /// <inheritdoc />
    public abstract string DisplayName { get; }

    /// <summary>Bu sağlayıcının kullandığı adlandırılmış <see cref="HttpClient"/>.</summary>
    protected abstract string ClientName { get; }

    /// <summary>Ayarda adres verilmediğinde kullanılacak API kökü.</summary>
    protected abstract string DefaultApiUrl { get; }

    /// <summary>Yorum uç noktasının adresini kurar.</summary>
    /// <param name="settings">Kanal ayarları.</param>
    /// <param name="targetNumber">PR/MR ya da issue numarası.</param>
    /// <param name="isPullRequest">
    /// Numara görevin bağlı olduğu PR/MR'dan mı geldi. GitLab'de iki kaynak ayrı uç
    /// noktalar; GitHub'da pull request'ler issue uç noktasını paylaşıyor.
    /// </param>
    protected abstract string BuildCommentUrl(GitCommentSettings settings, int targetNumber, bool isPullRequest);

    /// <summary>Kimlik başlığını ekler.</summary>
    /// <param name="request">Giden istek.</param>
    /// <param name="settings">Kanal ayarları.</param>
    protected abstract void ApplyAuthentication(HttpRequestMessage request, GitCommentSettings settings);

    /// <summary>Yorum gövdesinin JSON alan adı (<c>body</c> ya da <c>note</c>).</summary>
    protected abstract string CommentField { get; }

    /// <inheritdoc />
    public async Task<NotificationResult> SendAsync(
        NotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var settings = GitCommentSettings.Parse(message.SettingsJson, DefaultApiUrl);

        if (!settings.IsValid)
        {
            return NotificationResult.Permanent(
                $"{DisplayName} ayarları eksik. 'repository' ve 'token' zorunlu, 'apiUrl' geçerli bir adres olmalı.");
        }

        var (target, isPullRequest) = ResolveTarget(message, settings);

        if (target == 0)
        {
            // Hedefsiz bildirim hata değil: görev bir PR'a bağlı değilse yazacak yer yoktur.
            // Kalıcı sayılıyor ki dağıtıcı aynı kaydı boşuna yeniden denemesin.
            return NotificationResult.Permanent(
                "Yorum yazılacak PR/MR bulunamadı: görev bir pull request'e bağlı değil ve " +
                "kanalda yedek issue numarası tanımlı değil.");
        }

        try
        {
            var client = _httpClientFactory.CreateClient(ClientName);

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                BuildCommentUrl(settings, target, isPullRequest))
            {
                Content = JsonContent.Create(new Dictionary<string, string>
                {
                    [CommentField] = BuildComment(message),
                }),
            };

            ApplyAuthentication(request, settings);

            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "{Provider} yorumu yazıldı: {Repository}#{Target}, kayıt {NotificationId}.",
                    DisplayName,
                    settings.Repository,
                    target,
                    message.NotificationId);

                return NotificationResult.Success();
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var error = $"{DisplayName} HTTP {(int)response.StatusCode}: {Trim(body)}";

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
            return NotificationResult.Transient($"{DisplayName} zaman aşımı: {exception.Message}");
        }
        catch (HttpRequestException exception)
        {
            return NotificationResult.Transient($"{DisplayName} ağ hatası: {exception.Message}");
        }
        catch (Exception exception) when (exception is FormatException or InvalidOperationException or UriFormatException)
        {
            return NotificationResult.Permanent($"{DisplayName} yapılandırması geçersiz: {exception.Message}");
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Yorum geri çekilmiyor. Silinen bir görevin yorumunu sessizce kaldırmak, PR'ı okuyan
    /// insanların gördüğü tartışmayı geriye dönük değiştirmek olurdu; kayıt orada kalır.
    /// </remarks>
    public Task<bool> RevokeAsync(
        string providerMessageId,
        string settingsJson,
        CancellationToken cancellationToken = default) => Task.FromResult(false);

    /// <summary>
    /// Yorumun yazılacağı numarayı çözer: önce görevin PR/MR numarası, o yoksa kanaldaki
    /// yedek issue numarası. Hiçbiri yoksa numara sıfır döner.
    /// </summary>
    private static (int Number, bool IsPullRequest) ResolveTarget(
        NotificationMessage message,
        GitCommentSettings settings)
    {
        if (message.Context is { } context
            && context.TryGetValue(RepositoryLinks.PullRequestMetadataKey, out var raw)
            && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fromTask)
            && fromTask > 0)
        {
            return (fromTask, true);
        }

        return int.TryParse(settings.FallbackIssueNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fallback)
               && fallback > 0
            ? (fallback, false)
            : (0, false);
    }

    /// <summary>
    /// Markdown yorum gövdesi. Başlık ve gövde bildirimle aynı; sonuna panel bağlantısı
    /// eklenir ki PR'ı okuyan kişi ayrıntıya gidebilsin.
    /// </summary>
    private static string BuildComment(NotificationMessage message)
    {
        var builder = new StringBuilder();

        builder.Append("**").Append(message.Title).Append("**\n\n");
        builder.Append(message.Body.ReplaceLineEndings("\n"));

        if (!string.IsNullOrWhiteSpace(message.ClickUrl))
        {
            builder.Append("\n\n[Görev ayrıntısı](").Append(message.ClickUrl).Append(')');
        }

        return builder.ToString();
    }

    /// <summary>5xx ve 429 geçicidir; kalan 4xx yanıtları yapılandırma ya da yetki hatasıdır.</summary>
    private static bool IsRetryable(HttpStatusCode statusCode) =>
        (int)statusCode >= 500 || statusCode == HttpStatusCode.TooManyRequests;

    private static string Trim(string value)
    {
        var single = value.ReplaceLineEndings(" ").Trim();
        return single.Length <= 300 ? single : single[..300];
    }
}
