namespace AiTaskNotifier.Domain.Enums;

/// <summary>
/// Bildirimin gönderileceği kanal. Her değer bir <c>INotificationProvider</c> ile eşleşir.
/// </summary>
public enum NotificationChannel
{
    /// <summary>ntfy.sh (veya self-hosted ntfy) push servisi.</summary>
    Ntfy = 0,

    /// <summary>Telegram Bot API.</summary>
    Telegram = 1,

    /// <summary>Discord webhook.</summary>
    Discord = 2,

    /// <summary>Slack incoming webhook.</summary>
    Slack = 3,

    /// <summary>SMTP e-posta.</summary>
    Email = 4,

    /// <summary>WhatsApp Cloud API.</summary>
    WhatsApp = 5,

    /// <summary>Genel amaçlı HTTP webhook.</summary>
    Webhook = 6,

    /// <summary>GitHub pull request / issue yorumu.</summary>
    GitHub = 7,

    /// <summary>GitLab merge request / issue notu.</summary>
    GitLab = 8,

    /// <summary>Kendi mobil uygulamamız (Firebase Cloud Messaging).</summary>
    MobileApp = 9,
}
