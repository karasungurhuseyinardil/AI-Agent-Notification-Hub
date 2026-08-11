using AiTaskNotifier.Domain.Common;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// Yönetim paneline giriş yapan kişi. Parolanın kendisi saklanmaz; yalnızca tuzlu
/// PBKDF2 türetmesi tutulur.
/// </summary>
public sealed class User : BaseEntity, IAuditableEntity
{
    /// <summary>
    /// Giriş kimliği. Her zaman <see cref="Normalize"/> geçirilmiş hâliyle saklanır;
    /// veritabanı harf duyarlılığı sağlayıcıya göre değiştiği için karşılaştırmayı
    /// veritabanına bırakmıyoruz.
    /// </summary>
    public required string Email { get; set; }

    /// <summary>Parolanın kodlanmış PBKDF2 türetmesi (algoritma.tur.tuz.hash).</summary>
    public required string PasswordHash { get; set; }

    /// <summary>Panelde gösterilen ad.</summary>
    public required string DisplayName { get; set; }

    /// <summary>
    /// Rolü. Yalnızca kullanıcı yönetimine erişimi belirler; görev ve anahtar verisi
    /// her rolde sahibine kilitlidir.
    /// </summary>
    public UserRole Role { get; set; } = UserRole.Member;

    /// <summary>Hesap giriş yapabilir durumda mı.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Son başarılı giriş anı (UTC).</summary>
    public DateTimeOffset? LastLoginAt { get; set; }

    /// <summary>
    /// Art arda başarısız giriş sayısı. Başarılı girişte sıfırlanır; kilitlenme eşiğinin
    /// sayacıdır.
    /// </summary>
    public int FailedLoginCount { get; set; }

    /// <summary>Bu ana kadar giriş denemeleri reddedilir (UTC). Boşsa kilit yok.</summary>
    public DateTimeOffset? LockedUntil { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Hesabın verilen anda giriş yapabilir durumda olup olmadığını söyler.</summary>
    /// <param name="now">Kontrol anı (UTC).</param>
    public bool CanSignInAt(DateTimeOffset now) =>
        IsActive && (LockedUntil is null || LockedUntil.Value <= now);

    /// <summary>Giriş kimliğini saklama ve arama için tek biçime indirger.</summary>
    /// <param name="email">Ham giriş kimliği.</param>
    public static string Normalize(string email) =>
        (email ?? string.Empty).Trim().ToLowerInvariant();
}
