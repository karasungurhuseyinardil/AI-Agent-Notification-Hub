namespace AiTaskNotifier.Domain.Enums;

/// <summary>
/// Outbox kaydının teslim durumu.
/// </summary>
public enum NotificationDeliveryStatus
{
    /// <summary>Kuyrukta, henüz gönderilmedi.</summary>
    Pending = 0,

    /// <summary>Dispatcher tarafından işleniyor.</summary>
    Sending = 1,

    /// <summary>Sağlayıcı kabul etti.</summary>
    Sent = 2,

    /// <summary>Tüm denemeler tükendi.</summary>
    Failed = 3,

    /// <summary>Gönderim öncesi iptal edildi (ör. kanal devre dışı bırakıldı).</summary>
    Cancelled = 4,
}
