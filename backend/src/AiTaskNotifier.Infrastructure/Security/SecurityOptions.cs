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

    /// <summary>Dakikada izin verilen istek sayısı (API anahtarı başına).</summary>
    public int RateLimitPerMinute { get; set; } = 300;

    /// <summary>Hız sınırına takılan isteklerin kuyruk kapasitesi.</summary>
    public int RateLimitQueueLimit { get; set; }
}
