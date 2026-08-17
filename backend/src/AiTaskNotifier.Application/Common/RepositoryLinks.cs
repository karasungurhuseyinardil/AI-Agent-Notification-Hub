using System.Text.RegularExpressions;

namespace AiTaskNotifier.Application.Common;

/// <summary>
/// Git uzak adresinden tarayıcıda açılabilir bağlantılar üretir.
/// </summary>
/// <remarks>
/// Agent'lar uzak adresi <c>git remote get-url origin</c> ile bildiriyor ve o adres SSH
/// (<c>git@github.com:sahip/depo.git</c>) ya da HTTPS olabiliyor; ikisi de tarayıcıda
/// açılmaz. Burada normalleştirilip commit ve dal adresleri kuruluyor.
/// <para>
/// Sağlayıcı yolları farklı: GitHub <c>/commit/</c> ve <c>/tree/</c>, GitLab <c>/-/commit/</c>
/// ve <c>/-/tree/</c> kullanıyor. Tanınmayan sunucuda yalnızca depo adresi döner —
/// uydurulmuş bir yol, çalışmayan bir bağlantı demekti.
/// </para>
/// </remarks>
public static class RepositoryLinks
{
    /// <summary>Uzak adresi taşıyan metadata anahtarı.</summary>
    public const string RemoteUrlMetadataKey = "repositoryUrl";

    /// <summary>Pull request / merge request numarasını taşıyan metadata anahtarı.</summary>
    public const string PullRequestMetadataKey = "pullRequestNumber";

    // scp benzeri SSH biçimi: git@sunucu:sahip/depo.git
    private static readonly Regex ScpLike = new(
        @"^(?:(?<user>[^@]+)@)?(?<host>[^:/]+):(?<path>.+)$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        TimeSpan.FromMilliseconds(100));

    /// <summary>
    /// Uzak adresi tarayıcıda açılabilir depo adresine çevirir; çözülemezse
    /// <see langword="null"/> döner.
    /// </summary>
    /// <param name="remoteUrl">Git uzak adresi (SSH ya da HTTPS).</param>
    public static string? WebUrl(string? remoteUrl)
    {
        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return null;
        }

        var value = remoteUrl.Trim();

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            // ssh://git@host/sahip/depo.git ve https://host/sahip/depo.git
            if (uri.Scheme is "http" or "https")
            {
                return Trim($"{uri.Scheme}://{uri.Host}{PortSuffix(uri)}{uri.AbsolutePath}");
            }

            if (uri.Scheme == "ssh")
            {
                return Trim($"https://{uri.Host}{uri.AbsolutePath}");
            }

            return null;
        }

        var match = ScpLike.Match(value);

        return match.Success
            ? Trim($"https://{match.Groups["host"].Value}/{match.Groups["path"].Value}")
            : null;
    }

    /// <summary>Commit adresini üretir; depo ya da commit bilinmiyorsa <see langword="null"/>.</summary>
    /// <param name="remoteUrl">Git uzak adresi.</param>
    /// <param name="commitSha">Commit özeti.</param>
    public static string? CommitUrl(string? remoteUrl, string? commitSha)
    {
        var repository = WebUrl(remoteUrl);

        if (repository is null || string.IsNullOrWhiteSpace(commitSha))
        {
            return null;
        }

        return Segment(repository, "commit") is { } segment
            ? $"{repository}/{segment}/{commitSha.Trim()}"
            : null;
    }

    /// <summary>Dal adresini üretir; depo ya da dal bilinmiyorsa <see langword="null"/>.</summary>
    /// <param name="remoteUrl">Git uzak adresi.</param>
    /// <param name="branch">Dal adı.</param>
    public static string? BranchUrl(string? remoteUrl, string? branch)
    {
        var repository = WebUrl(remoteUrl);

        if (repository is null || string.IsNullOrWhiteSpace(branch))
        {
            return null;
        }

        return Segment(repository, "tree") is { } segment
            ? $"{repository}/{segment}/{Uri.EscapeDataString(branch.Trim()).Replace("%2F", "/", StringComparison.Ordinal)}"
            : null;
    }

    /// <summary>
    /// Pull request / merge request adresini üretir. Numara metadata'dan gelir; agent
    /// bildirmediyse bağlantı da yoktur.
    /// </summary>
    /// <param name="remoteUrl">Git uzak adresi.</param>
    /// <param name="number">PR/MR numarası.</param>
    public static string? PullRequestUrl(string? remoteUrl, string? number)
    {
        var repository = WebUrl(remoteUrl);

        if (repository is null || string.IsNullOrWhiteSpace(number) || !int.TryParse(number, out var parsed))
        {
            return null;
        }

        if (IsGitLab(repository))
        {
            return $"{repository}/-/merge_requests/{parsed}";
        }

        return IsGitHub(repository) ? $"{repository}/pull/{parsed}" : null;
    }

    /// <summary>
    /// Sağlayıcıya göre yol parçasını verir. GitLab tüm alt yollarını <c>/-/</c> altında
    /// tutuyor; bu ayırıcı olmadan adres, aynı adı taşıyan bir alt gruba çözülebiliyor.
    /// </summary>
    private static string? Segment(string repository, string kind)
    {
        if (IsGitLab(repository))
        {
            return $"-/{kind}";
        }

        return IsGitHub(repository) ? kind : null;
    }

    private static bool IsGitHub(string repository) =>
        repository.Contains("github.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsGitLab(string repository) =>
        repository.Contains("gitlab", StringComparison.OrdinalIgnoreCase);

    private static string PortSuffix(Uri uri) => uri.IsDefaultPort ? string.Empty : $":{uri.Port}";

    /// <summary>Sondaki <c>.git</c> ve eğik çizgiyi atar; adres tarayıcıda böyle açılır.</summary>
    private static string Trim(string url)
    {
        var trimmed = url.TrimEnd('/');

        return trimmed.EndsWith(".git", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^4]
            : trimmed;
    }
}
