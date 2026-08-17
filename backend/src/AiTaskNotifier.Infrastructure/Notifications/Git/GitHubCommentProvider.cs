using System.Net.Http.Headers;
using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Infrastructure.Notifications.Git;

/// <summary>
/// Görev sonucunu GitHub pull request'ine (ya da issue'ya) yorum olarak yazar.
/// </summary>
/// <remarks>
/// GitHub'da pull request'ler issue uç noktasını paylaşır: yorum
/// <c>/repos/{sahip}/{depo}/issues/{numara}/comments</c> adresine yazılır ve PR'da görünür.
/// </remarks>
public sealed class GitHubCommentProvider : GitCommentProviderBase
{
    /// <summary>Bu sağlayıcının kullandığı adlandırılmış <see cref="HttpClient"/>.</summary>
    public const string HttpClientName = "github";

    /// <summary>Yeni bir <see cref="GitHubCommentProvider"/> oluşturur.</summary>
    /// <param name="httpClientFactory">HTTP istemci fabrikası.</param>
    /// <param name="logger">Günlükçü.</param>
    public GitHubCommentProvider(IHttpClientFactory httpClientFactory, ILogger<GitHubCommentProvider> logger)
        : base(httpClientFactory, logger)
    {
    }

    /// <inheritdoc />
    public override NotificationChannel Channel => NotificationChannel.GitHub;

    /// <inheritdoc />
    public override string DisplayName => "GitHub";

    /// <inheritdoc />
    protected override string ClientName => HttpClientName;

    /// <inheritdoc />
    protected override string DefaultApiUrl => "https://api.github.com";

    /// <inheritdoc />
    protected override string CommentField => "body";

    /// <inheritdoc />
    protected override string BuildCommentUrl(GitCommentSettings settings, int targetNumber, bool isPullRequest) =>
        $"{settings.ApiUrl}/repos/{settings.Repository.Trim('/')}/issues/{targetNumber}/comments";

    /// <inheritdoc />
    protected override void ApplyAuthentication(HttpRequestMessage request, GitCommentSettings settings)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.Token);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");

        // Sürüm sabitleniyor: GitHub API'si sürüm başlığı olmadan varsayılanı kullanıyor ve
        // varsayılan zamanla değişebiliyor.
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
    }
}
