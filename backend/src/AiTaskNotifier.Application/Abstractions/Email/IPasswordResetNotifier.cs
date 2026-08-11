namespace AiTaskNotifier.Application.Abstractions.Email;

/// <summary>
/// Parola sıfırlama bağlantısını kullanıcıya ulaştırır.
/// </summary>
/// <remarks>
/// Bağlantının kurulduğu genel adres ve belirtecin ömrü yapılandırma değerleridir ve
/// Infrastructure katmanında durur. Kullanım senaryosu yalnızca "şu kullanıcıya şu
/// belirteci gönder" der; e-postanın metnini, biçimini ve adresini bilmez.
/// </remarks>
public interface IPasswordResetNotifier
{
    /// <summary>Sıfırlama akışı yapılandırılmış mı.</summary>
    bool IsEnabled { get; }

    /// <summary>Üretilen belirtecin geçerlilik süresi.</summary>
    TimeSpan TokenLifetime { get; }

    /// <summary>Sıfırlama bağlantısını gönderir.</summary>
    /// <param name="emailAddress">Alıcı adresi.</param>
    /// <param name="displayName">Kullanıcının görünen adı.</param>
    /// <param name="rawToken">Bağlantıya konacak ham belirteç.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task SendAsync(
        string emailAddress,
        string displayName,
        string rawToken,
        CancellationToken cancellationToken = default);
}
