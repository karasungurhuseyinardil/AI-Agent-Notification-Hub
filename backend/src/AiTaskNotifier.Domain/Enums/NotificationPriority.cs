namespace AiTaskNotifier.Domain.Enums;

/// <summary>
/// Kanal bağımsız bildirim önceliği. Sağlayıcılar bunu kendi ölçeklerine çevirir.
/// </summary>
public enum NotificationPriority
{
    /// <summary>Sessiz bildirim.</summary>
    Min = 1,

    /// <summary>Düşük öncelik.</summary>
    Low = 2,

    /// <summary>Varsayılan öncelik.</summary>
    Default = 3,

    /// <summary>Yüksek öncelik, titreşim/ses.</summary>
    High = 4,

    /// <summary>Acil; rahatsız etme modunu deler.</summary>
    Urgent = 5,
}
