using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.Users;

/// <summary>Yönetim ekranında listelenen kullanıcı.</summary>
/// <param name="Id">Kullanıcı kimliği.</param>
/// <param name="Email">Giriş kimliği.</param>
/// <param name="DisplayName">Panelde gösterilen ad.</param>
/// <param name="Role">Rolü.</param>
/// <param name="IsActive">Hesap giriş yapabilir durumda mı.</param>
/// <param name="LastLoginAt">Son başarılı giriş anı (UTC).</param>
/// <param name="LockedUntil">Kilit bitiş anı (UTC); kilit yoksa <see langword="null"/>.</param>
/// <param name="CreatedAt">Hesabın açılma anı (UTC).</param>
public sealed record UserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    UserRole Role,
    bool IsActive,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset? LockedUntil,
    DateTimeOffset CreatedAt);

/// <summary>Yeni kullanıcı isteği. Yalnızca <see cref="UserRole.Admin"/> çağırabilir.</summary>
/// <param name="Email">Giriş kimliği.</param>
/// <param name="Password">Başlangıç parolası.</param>
/// <param name="DisplayName">Panelde gösterilen ad; boşsa e-postanın kullanıcı adı kısmı kullanılır.</param>
/// <param name="Role">Rolü; verilmezse <see cref="UserRole.Member"/>.</param>
public sealed record CreateUserRequest(
    string Email,
    string Password,
    string? DisplayName = null,
    UserRole? Role = null);

/// <summary>Kullanıcı güncelleme isteği. Verilmeyen alanlar değişmez.</summary>
/// <param name="DisplayName">Yeni görünen ad.</param>
/// <param name="Role">Yeni rol.</param>
/// <param name="IsActive">Hesap etkin mi.</param>
public sealed record UpdateUserRequest(
    string? DisplayName = null,
    UserRole? Role = null,
    bool? IsActive = null);

/// <summary>Yöneticinin başka bir kullanıcının parolasını sıfırlaması.</summary>
/// <param name="NewPassword">Yeni parola.</param>
public sealed record ResetUserPasswordRequest(string NewPassword);
