namespace AiTaskNotifier.Infrastructure.Email;

/// <summary>
/// SMTP gönderim ayarları. Sağlayıcıdan bağımsızdır: Resend, Brevo, Mailgun, Gmail ya da
/// kendi sunucunuz — hepsi standart SMTP konuşur.
/// </summary>
public sealed class EmailOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Email";

    /// <summary>SMTP sunucusu (ör. <c>smtp.resend.com</c>). Boşsa e-posta gönderimi kapalıdır.</summary>
    public string? Host { get; set; }

    /// <summary>SMTP portu. 587 STARTTLS, 465 örtük TLS.</summary>
    public int Port { get; set; } = 587;

    /// <summary>SMTP kullanıcı adı.</summary>
    public string? UserName { get; set; }

    /// <summary>SMTP parolası ya da API anahtarı.</summary>
    public string? Password { get; set; }

    /// <summary>Gönderen adresi. Sağlayıcıda doğrulanmış bir alan adına ait olmalıdır.</summary>
    public string? FromAddress { get; set; }

    /// <summary>Gönderen adı.</summary>
    public string FromName { get; set; } = "AI Task Notifier";

    /// <summary>
    /// Parola sıfırlama bağlantısının önüne konacak genel adres (ör. <c>https://ad.onrender.com</c>).
    /// </summary>
    /// <remarks>
    /// Adres isteğin <c>Host</c> başlığından üretilmiyor: saldırgan sahte bir başlıkla
    /// sıfırlama isteği tetikleyip bağlantının kendi alan adını göstermesini sağlayabilir,
    /// gerçek kullanıcı da e-postadaki bağlantıya tıklayınca belirtecini saldırgana verirdi.
    /// Bu yüzden adres yapılandırmadan okunuyor ve boşsa sıfırlama akışı hiç açılmıyor.
    /// </remarks>
    public string? AppBaseUrl { get; set; }

    /// <summary>Sıfırlama belirtecinin geçerlilik süresi (dakika).</summary>
    public int ResetTokenLifetimeMinutes { get; set; } = 60;

    /// <summary>Gönderimin çalışabilmesi için gereken tüm alanlar dolu mu.</summary>
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) &&
        !string.IsNullOrWhiteSpace(FromAddress) &&
        !string.IsNullOrWhiteSpace(AppBaseUrl);
}
