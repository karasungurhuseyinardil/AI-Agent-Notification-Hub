using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// Bildirim kanalı yapılandırmalarına erişim.
/// </summary>
public interface INotificationChannelConfigRepository : IRepository<NotificationChannelConfig>
{
    /// <summary>Etkin tüm kanal yapılandırmalarını döner.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationChannelConfig>> GetEnabledAsync(CancellationToken cancellationToken = default);

    /// <summary>Belirli bir kanalın yapılandırmalarını döner.</summary>
    /// <param name="channel">Kanal.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationChannelConfig>> GetByChannelAsync(
        NotificationChannel channel,
        CancellationToken cancellationToken = default);
}
