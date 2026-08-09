namespace AiTaskNotifier.Infrastructure.Notifications;

/// <summary>
/// Arka plan bildirim dağıtıcısının ayarları.
/// </summary>
public sealed class NotificationDispatcherOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Notifications:Dispatcher";

    /// <summary>Kuyruk yoklama aralığı (saniye).</summary>
    public int PollIntervalSeconds { get; set; } = 2;

    /// <summary>Tek turda işlenecek en fazla kayıt sayısı.</summary>
    public int BatchSize { get; set; } = 20;

    /// <summary>Bir kayıt için en fazla deneme sayısı.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Üstel geri çekilmenin taban süresi (saniye).</summary>
    public int BackoffBaseSeconds { get; set; } = 5;

    /// <summary>Geri çekilmenin üst sınırı (saniye).</summary>
    public int BackoffMaxSeconds { get; set; } = 300;

    /// <summary>Tek gönderim denemesi için zaman aşımı (saniye).</summary>
    public int SendTimeoutSeconds { get; set; } = 15;

    /// <summary>Dağıtıcı etkin mi.</summary>
    public bool Enabled { get; set; } = true;
}
