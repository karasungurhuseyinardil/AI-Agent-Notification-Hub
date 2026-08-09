using AiTaskNotifier.Application.Contracts.ApiKeys;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Mapping;

/// <summary>
/// API anahtarlarını dış temsile çevirir. Ham anahtar hiçbir zaman burada üretilmez.
/// </summary>
public static class ApiKeyMappings
{
    /// <summary>Anahtarı maskeli temsile çevirir.</summary>
    /// <param name="apiKey">Kaynak anahtar.</param>
    public static ApiKeyResponse ToResponse(this ApiKey apiKey) => new(
        apiKey.Id,
        apiKey.Name,
        $"atn_****{apiKey.Last4}",
        apiKey.Scopes,
        apiKey.IsActive && apiKey.RevokedAt is null,
        apiKey.ExpiresAt,
        apiKey.LastUsedAt,
        apiKey.RevokedAt,
        apiKey.CreatedAt);
}
