using AiTaskNotifier.Domain.Common;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// Parola sıfırlama bağlantısındaki tek kullanımlık belirteç.
/// </summary>
/// <remarks>
/// Belirtecin kendisi saklanmaz, yalnızca SHA-256 özeti tutulur — API anahtarlarındaki
/// kural burada da geçerli: veritabanını okuyabilen biri, kimsenin hesabını ele
/// geçirebilecek bir değer bulmamalı.
/// </remarks>
public sealed class PasswordResetToken : BaseEntity
{
    /// <summary>Belirtecin ait olduğu kullanıcı.</summary>
    public Guid UserId { get; set; }

    /// <summary>Belirtecin ait olduğu kullanıcı.</summary>
    public User? User { get; set; }

    /// <summary>Ham belirtecin SHA-256 özeti (Base64).</summary>
    public required string TokenHash { get; set; }

    /// <summary>Geçerlilik bitişi (UTC).</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Kullanıldığı an (UTC). Doluysa belirteç bir daha çalışmaz.</summary>
    public DateTimeOffset? UsedAt { get; set; }

    /// <summary>Oluşturulma anı (UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Belirtecin verilen anda kullanılabilir olup olmadığını söyler.</summary>
    /// <param name="now">Kontrol anı (UTC).</param>
    public bool IsUsableAt(DateTimeOffset now) => UsedAt is null && ExpiresAt > now;
}
