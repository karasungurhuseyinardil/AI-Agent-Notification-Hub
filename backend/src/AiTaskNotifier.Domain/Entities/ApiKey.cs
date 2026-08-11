using AiTaskNotifier.Domain.Common;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// API anahtarı. Ham değer hiçbir zaman saklanmaz; yalnızca hash'i ve gösterim için
/// son dört karakteri tutulur.
/// </summary>
public sealed class ApiKey : BaseEntity, IAuditableEntity, IOwnedEntity
{
    /// <summary>
    /// Anahtarın sahibi. Anahtarla açılan görevler bu kullanıcıya yazılır — agent'ın
    /// hangi hesaba ait olduğu başka hiçbir yerden anlaşılamaz.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>Anahtarın insan tarafından okunabilir adı.</summary>
    public required string Name { get; set; }

    /// <summary>Ham anahtarın SHA-256 hash'i (Base64).</summary>
    public required string KeyHash { get; set; }

    /// <summary>Gösterim için anahtarın son dört karakteri.</summary>
    public required string Last4 { get; set; }

    /// <summary>Anahtarın yetki kümesi.</summary>
    public ApiKeyScope Scopes { get; set; } = ApiKeyScope.Agent;

    /// <summary>Anahtar kullanılabilir durumda mı.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Geçerlilik bitişi (UTC). Boşsa süresizdir.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    /// <summary>Son kullanım anı (UTC).</summary>
    public DateTimeOffset? LastUsedAt { get; set; }

    /// <summary>İptal edilme anı (UTC).</summary>
    public DateTimeOffset? RevokedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>
    /// Anahtarın verilen anda kimlik doğrulaması için kullanılabilir olup olmadığını söyler.
    /// </summary>
    /// <param name="now">Kontrol anı (UTC).</param>
    public bool IsUsableAt(DateTimeOffset now) =>
        IsActive &&
        RevokedAt is null &&
        (ExpiresAt is null || ExpiresAt.Value > now);

    /// <summary>Anahtarın belirtilen yetkiye sahip olup olmadığını söyler.</summary>
    /// <param name="scope">Aranan yetki.</param>
    public bool HasScope(ApiKeyScope scope) =>
        Scopes.HasFlag(ApiKeyScope.Admin) || Scopes.HasFlag(scope);
}
