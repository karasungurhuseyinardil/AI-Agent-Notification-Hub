using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Infrastructure.Notifications.Git;

/// <summary>
/// Görev sonucunu GitLab merge request'ine (ya da issue'ya) not olarak yazar.
/// </summary>
/// <remarks>
/// GitLab proje yolunu adres içinde kodlanmış bekliyor (<c>grup%2Fdepo</c>) ve merge
/// request'in kendi uç noktası var; issue ile aynı yolu paylaşmıyor. Not, PR/MR numarası
/// bilindiğinde merge request'e, bilinmediğinde kanaldaki yedek issue numarasına yazılır.
/// </remarks>
public sealed class GitLabCommentProvider : GitCommentProviderBase
{
    /// <summary>Bu sağlayıcının kullandığı adlandırılmış <see cref="HttpClient"/>.</summary>
    public const string HttpClientName = "gitlab";

    /// <summary>Yeni bir <see cref="GitLabCommentProvider"/> oluşturur.</summary>
    /// <param name="httpClientFactory">HTTP istemci fabrikası.</param>
    /// <param name="logger">Günlükçü.</param>
    public GitLabCommentProvider(IHttpClientFactory httpClientFactory, ILogger<GitLabCommentProvider> logger)
        : base(httpClientFactory, logger)
    {
    }

    /// <inheritdoc />
    public override NotificationChannel Channel => NotificationChannel.GitLab;

    /// <inheritdoc />
    public override string DisplayName => "GitLab";

    /// <inheritdoc />
    protected override string ClientName => HttpClientName;

    /// <inheritdoc />
    protected override string DefaultApiUrl => "https://gitlab.com/api/v4";

    /// <inheritdoc />
    protected override string CommentField => "body";

    /// <inheritdoc />
    protected override string BuildCommentUrl(GitCommentSettings settings, int targetNumber, bool isPullRequest)
    {
        var project = Uri.EscapeDataString(settings.Repository.Trim('/'));
        var resource = isPullRequest ? "merge_requests" : "issues";

        return $"{settings.ApiUrl}/projects/{project}/{resource}/{targetNumber}/notes";
    }

    /// <inheritdoc />
    protected override void ApplyAuthentication(HttpRequestMessage request, GitCommentSettings settings) =>
        request.Headers.Add("PRIVATE-TOKEN", settings.Token);
}
