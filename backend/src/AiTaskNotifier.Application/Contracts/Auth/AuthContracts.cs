using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.Auth;

/// <summary>Giriş isteği.</summary>
/// <param name="Email">Giriş kimliği.</param>
/// <param name="Password">Parola.</param>
public sealed record LoginRequest(string Email, string Password);

/// <summary>Kendi kendine kayıt isteği.</summary>
/// <param name="Email">Giriş kimliği.</param>
/// <param name="Password">Parola.</param>
/// <param name="DisplayName">Panelde gösterilecek ad; boşsa e-postadan üretilir.</param>
public sealed record RegisterRequest(
    string Email,
    string Password,
    string? DisplayName = null);

/// <summary>Parola sıfırlama bağlantısı isteği.</summary>
/// <param name="Email">Hesabın e-postası.</param>
public sealed record ForgotPasswordRequest(string Email);

/// <summary>Sıfırlama bağlantısındaki belirteçle parolayı değiştirme isteği.</summary>
/// <param name="Token">E-postayla gönderilen belirteç.</param>
/// <param name="NewPassword">Yeni parola.</param>
public sealed record ResetPasswordRequest(string Token, string NewPassword);

/// <summary>Parola değiştirme isteği.</summary>
/// <param name="CurrentPassword">Mevcut parola.</param>
/// <param name="NewPassword">Yeni parola.</param>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>Panelin açılışta sorduğu oturum durumu.</summary>
/// <param name="LoginRequired">Sistemde kullanıcı tanımlı mı; tanımlıysa panel giriş ister.</param>
/// <param name="SignedIn">İsteği yapanın geçerli bir oturumu var mı.</param>
/// <param name="RegistrationEnabled">
/// Kendi kendine kayıt açık mı; panel "Kayıt ol" sekmesini buna bakarak gösterir.
/// </param>
/// <param name="PasswordResetEnabled">
/// E-posta gönderimi yapılandırılmış mı; panel "Parolamı unuttum" bağlantısını buna
/// bakarak gösterir. SMTP tanımlı değilken bağlantı hiç çıkmaz, çünkü tıklayan kişiye
/// asla ulaşmayacak bir e-posta vaat edilmiş olurdu.
/// </param>
public sealed record AuthStatusResponse(
    bool LoginRequired,
    bool SignedIn,
    bool RegistrationEnabled,
    bool PasswordResetEnabled);

/// <summary>Oturum açmış kullanıcı.</summary>
/// <param name="Id">Kullanıcı kimliği.</param>
/// <param name="Email">Giriş kimliği.</param>
/// <param name="DisplayName">Panelde gösterilen ad.</param>
/// <param name="Role">Rolü; panel kullanıcı yönetimi menüsünü buna bakarak gösterir.</param>
/// <param name="LastLoginAt">Bir önceki giriş anı (UTC).</param>
public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    UserRole Role,
    DateTimeOffset? LastLoginAt);
