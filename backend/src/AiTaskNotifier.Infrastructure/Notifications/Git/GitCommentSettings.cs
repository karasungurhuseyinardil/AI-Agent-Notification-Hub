using AiTaskNotifier.Application.Common;

namespace AiTaskNotifier.Infrastructure.Notifications.Git;

/// <summary>
/// GitHub ve GitLab yorum kanallarının ortak ayarları.
/// </summary>
/// <remarks>
/// Depo adı ayarda tutuluyor, görevden okunmuyor: yorumun nereye yazılacağına kanal sahibi
/// karar vermeli. Görevin bildirdiği uzak adrese güvenmek, herhangi bir agent'ın istediği
/// depoya yorum yazdırabilmesi demekti.
/// </remarks>
public sealed class GitCommentSettings
{
    /// <summary>Depo tanımlayıcısı: GitHub'da <c>sahip/depo</c>, GitLab'de yol ya da sayısal proje kimliği.</summary>
    public string Repository { get; init; } = string.Empty;

    /// <summary>Erişim jetonu.</summary>
    public string Token { get; init; } = string.Empty;

    /// <summary>API kök adresi; şirket içi kurulumlar için değiştirilir.</summary>
    public string ApiUrl { get; init; } = string.Empty;

    /// <summary>
    /// Görevde PR/MR numarası yoksa yorumun yazılacağı sabit issue numarası. Boşsa
    /// hedefsiz bildirim atlanır.
    /// </summary>
    public string? FallbackIssueNumber { get; init; }

    /// <summary>Gönderim için yeterli mi.</summary>
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(Repository)
        && !string.IsNullOrWhiteSpace(Token)
        && Uri.TryCreate(ApiUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>JSON ayar metnini çözer.</summary>
    /// <param name="settingsJson">Kaynak JSON.</param>
    /// <param name="defaultApiUrl">Ayar boşsa kullanılacak API kökü.</param>
    public static GitCommentSettings Parse(string? settingsJson, string defaultApiUrl)
    {
        var values = JsonDictionary.Deserialize(settingsJson);

        return new GitCommentSettings
        {
            Repository = Get(values, "repository") ?? string.Empty,
            Token = Get(values, "token") ?? string.Empty,
            ApiUrl = Get(values, "apiUrl") is { Length: > 0 } url ? url.TrimEnd('/') : defaultApiUrl,
            FallbackIssueNumber = Get(values, "issueNumber"),
        };
    }

    private static string? Get(IReadOnlyDictionary<string, string> values, string key)
    {
        foreach (var pair in values)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(pair.Value) ? null : pair.Value.Trim();
            }
        }

        return null;
    }
}
