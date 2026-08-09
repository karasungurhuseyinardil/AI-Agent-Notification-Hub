using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.ApiKeys;

/// <summary>Yeni API anahtarı isteği.</summary>
/// <param name="Name">Anahtarın adı.</param>
/// <param name="Scopes">Yetki kümesi. Boşsa <see cref="ApiKeyScope.Agent"/>.</param>
/// <param name="ExpiresAt">Geçerlilik bitişi.</param>
public sealed record CreateApiKeyRequest(
    string Name,
    ApiKeyScope? Scopes = null,
    DateTimeOffset? ExpiresAt = null);

/// <summary>
/// Yeni üretilen anahtar. Ham değer yalnızca bu yanıtta döner, bir daha gösterilemez.
/// </summary>
/// <param name="Id">Kayıt kimliği.</param>
/// <param name="Name">Ad.</param>
/// <param name="Key">Ham anahtar — güvenli bir yere kaydedin.</param>
/// <param name="Scopes">Yetki kümesi.</param>
/// <param name="ExpiresAt">Geçerlilik bitişi.</param>
/// <param name="CreatedAt">Oluşturulma anı.</param>
public sealed record CreatedApiKeyResponse(
    Guid Id,
    string Name,
    string Key,
    ApiKeyScope Scopes,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt);

/// <summary>API anahtarının maskeli temsili.</summary>
/// <param name="Id">Kayıt kimliği.</param>
/// <param name="Name">Ad.</param>
/// <param name="MaskedKey">Maskelenmiş gösterim.</param>
/// <param name="Scopes">Yetki kümesi.</param>
/// <param name="IsActive">Etkin mi.</param>
/// <param name="ExpiresAt">Geçerlilik bitişi.</param>
/// <param name="LastUsedAt">Son kullanım.</param>
/// <param name="RevokedAt">İptal anı.</param>
/// <param name="CreatedAt">Oluşturulma anı.</param>
public sealed record ApiKeyResponse(
    Guid Id,
    string Name,
    string MaskedKey,
    ApiKeyScope Scopes,
    bool IsActive,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? RevokedAt,
    DateTimeOffset CreatedAt);
