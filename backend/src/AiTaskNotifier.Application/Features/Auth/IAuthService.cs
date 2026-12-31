using AiTaskNotifier.Application.Contracts.Auth;

namespace AiTaskNotifier.Application.Features.Auth;

/// <summary>
/// Panel oturumu kullanım senaryoları.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Kimlik bilgilerini doğrular. Başarısızsa <see cref="Common.Exceptions.BadRequestException"/>
    /// yerine <c>null</c> döner; çağıran taraf hangi alanın yanlış olduğunu sızdırmadan
    /// tek bir hata mesajı üretir.
    /// </summary>
    /// <param name="request">Giriş isteği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<CurrentUserResponse?> SignInAsync(LoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Panelin giriş ekranı göstermesi gerekip gerekmediğini söyler. Hiç kullanıcı
    /// tanımlanmamışsa (yerel/taşınabilir kurulum) panel eski gibi API anahtarıyla çalışır.
    /// </summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<bool> IsLoginRequiredAsync(CancellationToken cancellationToken = default);

    /// <summary>Kendi kendine kayıt şu anda mümkün mü.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<bool> IsRegistrationOpenAsync(CancellationToken cancellationToken = default);

    /// <summary>Parola sıfırlama akışı yapılandırılmış mı.</summary>
    bool IsPasswordResetEnabled { get; }

    /// <summary>
    /// Yeni bir hesap açar. Rol her zaman <see cref="Domain.Enums.UserRole.Member"/>'dır;
    /// kimse kendini yönetici yapamaz.
    /// </summary>
    /// <param name="request">Kayıt isteği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <exception cref="Common.Exceptions.BadRequestException">
    /// Kayıt kapalıysa ya da e-posta zaten kullanılıyorsa.
    /// </exception>
    Task<CurrentUserResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Parola sıfırlama bağlantısı gönderir.
    /// </summary>
    /// <remarks>
    /// Adres kayıtlı olmasa da sessizce başarılı döner: aksi hâlde uç nokta, hangi
    /// e-postaların sistemde kayıtlı olduğunu sorgulamaya yarayan bir araca dönerdi.
    /// </remarks>
    /// <param name="request">Sıfırlama isteği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task RequestPasswordResetAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Belirteçle parolayı değiştirir.</summary>
    /// <param name="request">Sıfırlama isteği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <exception cref="Common.Exceptions.BadRequestException">
    /// Belirteç geçersiz, kullanılmış ya da süresi dolmuşsa.
    /// </exception>
    Task ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Kimliğe göre kullanıcıyı getirir; yoksa ya da pasifse <c>null</c>.</summary>
    /// <param name="userId">Kullanıcı kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<CurrentUserResponse?> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kullanıcının güncel oturum damgasını döner; hesap yoksa, pasifse ya da kilitliyse
    /// <see langword="null"/>. Parola değiştiğinde damga değişir ve mevcut çerezler düşer.
    /// </summary>
    /// <param name="userId">Kullanıcı kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<string?> GetSessionStampAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Oturum açmış kullanıcının parolasını değiştirir.</summary>
    /// <param name="userId">Kullanıcı kimliği.</param>
    /// <param name="request">Parola değiştirme isteği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default);
}
