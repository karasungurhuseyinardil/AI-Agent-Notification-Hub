using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.Auth;

/// <summary>Giriş isteği.</summary>
/// <param name="Email">Giriş kimliği.</param>
/// <param name="Password">Parola.</param>
public sealed record LoginRequest(string Email, string Password);

/// <summary>Parola değiştirme isteği.</summary>
/// <param name="CurrentPassword">Mevcut parola.</param>
/// <param name="NewPassword">Yeni parola.</param>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>Panelin açılışta sorduğu oturum durumu.</summary>
/// <param name="LoginRequired">Sistemde kullanıcı tanımlı mı; tanımlıysa panel giriş ister.</param>
/// <param name="SignedIn">İsteği yapanın geçerli bir oturumu var mı.</param>
public sealed record AuthStatusResponse(bool LoginRequired, bool SignedIn);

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
