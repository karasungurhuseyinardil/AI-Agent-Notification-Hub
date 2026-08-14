namespace AiTaskNotifier.Infrastructure.Maintenance;

/// <summary>
/// Veritabanı yedeklerinin nereye, ne sıklıkla ve kaç tane alınacağı.
/// </summary>
public sealed class BackupOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Backup";

    /// <summary>
    /// Zamanlanmış yedekleme etkin mi. Kapalıyken arka plan turu hiç çalışmaz; uç noktadan
    /// elle yedek almak yine mümkündür.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Yedeklerin yazılacağı dizin. Göreli yol çalışma dizinine göre çözülür; taşınabilir
    /// dağıtımda çalışma dizini exe'nin klasörüdür, yani yedekler de flash bellekte kalır.
    /// </summary>
    public string Directory { get; set; } = "backups";

    /// <summary>Zamanlanmış yedekler arasındaki süre (saat).</summary>
    public int IntervalHours { get; set; } = 24;

    /// <summary>
    /// Kaç yedek saklanacağı. Tavanı aşan en eski dosyalar her yedekten sonra silinir;
    /// aksi hâlde günlük yedek diski tek başına doldururdu. <c>0</c> temizliği kapatır.
    /// </summary>
    public int RetainCount { get; set; } = 7;

    /// <summary>
    /// Uygulama açılışında bir yedek alınsın mı. Varsayılan kapalı: sık yeniden başlayan
    /// bir kurulumda her açılış bir yedek üretir ve saklama tavanı asıl günlük yedekleri
    /// birkaç dakika içinde silerdi.
    /// </summary>
    public bool RunOnStartup { get; set; }
}
