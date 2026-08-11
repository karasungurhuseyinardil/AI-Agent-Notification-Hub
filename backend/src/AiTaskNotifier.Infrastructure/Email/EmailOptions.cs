namespace AiTaskNotifier.Infrastructure.Email;

/// <summary>
/// E-posta gönderim ayarları. İki yol destekleniyor ve <see cref="ApiKey"/> hangisinin
/// kullanılacağını belirler.
/// </summary>
/// <remarks>
/// <para>
/// <b>Brevo API (HTTPS).</b> <see cref="ApiKey"/> doluysa gönderim 443 üzerinden yapılır.
/// Yönetilen barındırma platformlarının çoğu — Render'ın ücretsiz katmanı dâhil — giden
/// SMTP portlarını (25/465/587) istenmeyen posta kaynağı olmamak için kapatıyor; o
/// ortamlarda çalışan tek yol budur.
/// </para>
/// <para>
/// <b>SMTP.</b> <see cref="ApiKey"/> boş ve <see cref="Host"/> doluysa standart SMTP
/// kullanılır. Sağlayıcıdan bağımsızdır: Brevo, Resend, Mailgun, Gmail ya da kendi
/// sunucunuz. Kendi makinenizde ve SMTP'si açık sunucularda tercih edilebilir.
/// </para>
/// </remarks>
public sealed class EmailOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Email";

    /// <summary>
    /// Brevo API anahtarı (<c>xkeysib-</c> ile başlar). Doluysa gönderim HTTPS üzerinden
    /// yapılır ve SMTP alanları yok sayılır.
    /// </summary>
    /// <remarks>
    /// SMTP anahtarıyla (<c>xsmtpsib-</c>) karıştırmayın; ikisi ayrı kimlik bilgisidir.
    /// Brevo panelinde <b>SMTP &amp; API → API Keys</b> altından üretilir.
    /// </remarks>
    public string? ApiKey { get; set; }

    /// <summary>Brevo API adresi. Varsayılan dışında bir değere nadiren gerek olur.</summary>
    public string ApiUrl { get; set; } = "https://api.brevo.com/v3/smtp/email";

    /// <summary>SMTP sunucusu (ör. <c>smtp-relay.brevo.com</c>).</summary>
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

    /// <summary>Gönderim için ağ isteklerinin zaman aşımı (saniye).</summary>
    /// <remarks>
    /// Kısa tutuluyor: gönderim kullanıcının isteği içinde yapılıyor ve varsayılan
    /// değerlerle beklemek paneli dakikalarca "gönderiliyor" durumunda bırakabilir.
    /// Hızlı başarısız olmak, sessizce asılmaktan iyidir.
    /// </remarks>
    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>Gönderimin HTTPS API üzerinden mi yapılacağı.</summary>
    public bool UsesApi => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>Gönderimin çalışabilmesi için gereken tüm alanlar dolu mu.</summary>
    public bool IsConfigured =>
        (UsesApi || !string.IsNullOrWhiteSpace(Host)) &&
        !string.IsNullOrWhiteSpace(FromAddress) &&
        !string.IsNullOrWhiteSpace(AppBaseUrl);
}
