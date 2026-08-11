namespace AiTaskNotifier.Application.Abstractions.Security;

/// <summary>
/// Kendi kendine kaydın yapılandırmada açık olup olmadığını söyler.
/// </summary>
/// <remarks>
/// Ayar Infrastructure katmanında durur; bu arayüz, kullanım senaryosunun oraya
/// bağımlı olmaması için var.
/// </remarks>
public interface IRegistrationGate
{
    /// <summary>Kayıt yapılandırmada açık mı.</summary>
    /// <remarks>
    /// Tek başına yeterli değildir: kaydın gerçekten açılabilmesi için sistemde en az bir
    /// kullanıcının bulunması da gerekir (bkz. <see cref="Features.Auth.IAuthService"/>).
    /// Kullanıcısız kurulumda panel API anahtarı kipindedir ve kayıt anlamsızdır.
    /// </remarks>
    bool IsEnabled { get; }
}
