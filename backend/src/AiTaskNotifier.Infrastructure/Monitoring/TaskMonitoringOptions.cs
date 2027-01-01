namespace AiTaskNotifier.Infrastructure.Monitoring;

/// <summary>
/// Zaman aşımı gözcüsünün ayarları.
/// </summary>
public sealed class TaskMonitoringOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Tasks:Monitoring";

    /// <summary>Gözcü etkin mi.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Kontrol aralığı (saniye).</summary>
    public int CheckIntervalSeconds { get; set; } = 60;

    /// <summary>
    /// Görev kendi toleransını bildirmediyse geçerli olan sessizlik süresi (dakika).
    /// <c>0</c> tüm görevler için zaman aşımını kapatır.
    /// </summary>
    public int DefaultTimeoutMinutes { get; set; } = 120;

    /// <summary>
    /// Zaman aşımı kapalı olsa da bu kadar gün sessiz kalan görev bildirimsiz iptal edilir:
    /// agent çökmüştür ve görevi artık kimse kapatmayacaktır. <c>0</c> kapatır.
    /// </summary>
    public int AbandonAfterDays { get; set; } = 7;
}
