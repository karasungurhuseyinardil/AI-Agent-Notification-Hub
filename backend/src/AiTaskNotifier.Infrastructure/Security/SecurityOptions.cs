namespace AiTaskNotifier.Infrastructure.Security;

/// <summary>
/// Güvenlik ayarları.
/// </summary>
public sealed class SecurityOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Security";

    /// <summary>API anahtarının taşındığı başlık.</summary>
    public string HeaderName { get; set; } = "X-Api-Key";

    /// <summary>
    /// İlk açılışta seed edilecek anahtar. Boş bırakılırsa sistem bir anahtar üretir ve
    /// yalnızca bir kez günlüğe yazar.
    /// </summary>
    public string? BootstrapApiKey { get; set; }

    /// <summary>Bootstrap anahtarının adı.</summary>
    public string BootstrapApiKeyName { get; set; } = "Bootstrap";

    /// <summary>
    /// İlk açılışta oluşturulacak panel kullanıcısının e-postası. Boş bırakılırsa
    /// kullanıcı oluşturulmaz ve panele giriş yapılamaz.
    /// </summary>
    public string? BootstrapUserEmail { get; set; }

    /// <summary>
    /// İlk açılışta oluşturulacak panel kullanıcısının parolası. Boş bırakılırsa parola
    /// üretilir ve ilk çalıştırma dosyasına yazılır.
    /// </summary>
    public string? BootstrapUserPassword { get; set; }

    /// <summary>Panelde gösterilecek ad.</summary>
    public string BootstrapUserDisplayName { get; set; } = "Yönetici";

    /// <summary>Oturum çerezinin geçerlilik süresi (gün).</summary>
    public int SessionLifetimeDays { get; set; } = 14;

    /// <summary>
    /// Oturum çerezi yalnızca HTTPS üzerinden gönderilsin mi. Boş bırakılırsa ortama göre
    /// karar verilir: Development dışında açık. Düz HTTP dinleyen bir kurulumda açık
    /// kalırsa tarayıcı çerezi hiç saklamaz ve giriş sessizce başarısız olur.
    /// </summary>
    public bool? UseSecureCookies { get; set; }

    /// <summary>Dakikada izin verilen istek sayısı (API anahtarı başına).</summary>
    public int RateLimitPerMinute { get; set; } = 300;

    /// <summary>Hız sınırına takılan isteklerin kuyruk kapasitesi.</summary>
    public int RateLimitQueueLimit { get; set; }
}
