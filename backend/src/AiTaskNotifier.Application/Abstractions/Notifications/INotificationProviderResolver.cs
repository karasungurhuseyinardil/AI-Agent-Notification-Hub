using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>
/// Kayıtlı sağlayıcıları kanala göre indeksler.
/// </summary>
public interface INotificationProviderResolver
{
    /// <summary>Kanal için kayıtlı sağlayıcıyı döner; yoksa <see langword="null"/>.</summary>
    /// <param name="channel">Aranan kanal.</param>
    INotificationProvider? Resolve(NotificationChannel channel);

    /// <summary>Sistemde kayıtlı tüm kanallar.</summary>
    IReadOnlyList<NotificationChannel> SupportedChannels { get; }
}
