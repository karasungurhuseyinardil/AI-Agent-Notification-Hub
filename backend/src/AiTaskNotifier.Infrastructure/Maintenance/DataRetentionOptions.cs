namespace AiTaskNotifier.Infrastructure.Maintenance;

/// <summary>
/// Eski kayıtların ne kadar süre saklanacağını belirler.
/// </summary>
public sealed class DataRetentionOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Retention";

    /// <summary>Temizlik etkin mi. Kapalıyken hiçbir kayıt silinmez.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Bitmiş görevlerin saklanma süresi (gün). <c>0</c> görev temizliğini kapatır.
    /// Çalışan ve bekleyen görevler yaşına bakılmaksızın korunur.
    /// </summary>
    public int TaskDays { get; set; } = 90;

    /// <summary>
    /// Bildirim kayıtlarının saklanma süresi (gün). <c>0</c> bildirim temizliğini kapatır.
    /// Görevlerden kısa tutuluyor: bildirim geçmişi hızlı büyür ve geriye dönük değeri azdır.
    /// </summary>
    public int NotificationDays { get; set; } = 30;

    /// <summary>Tarama aralığı (saat).</summary>
    public int IntervalHours { get; set; } = 24;

    /// <summary>
    /// Tek turda silinecek en fazla kayıt sayısı. Bir yılın birikmiş verisini tek işlemde
    /// silmek SQLite'ı uzun süre kilitler; tur başına tavan koyup kalanı sonraki tura
    /// bırakmak paneli yanıt verir hâlde tutar.
    /// </summary>
    public int BatchSize { get; set; } = 5_000;
}
