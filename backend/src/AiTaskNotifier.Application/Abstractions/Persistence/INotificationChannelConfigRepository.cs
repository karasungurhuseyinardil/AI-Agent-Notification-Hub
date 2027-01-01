using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// Bildirim kanalı yapılandırmalarına erişim.
/// </summary>
public interface INotificationChannelConfigRepository : IRepository<NotificationChannelConfig>
{
    /// <summary>İsteği yapan tarafa görünen etkin kanal yapılandırmalarını döner.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationChannelConfig>> GetEnabledAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Belirtilen kullanıcıya ait etkin kanal yapılandırmalarını döner.
    /// </summary>
    /// <remarks>
    /// Global sahiplik filtresini atlar ve sahibi açıkça alır: arka plan servisleri
    /// (zaman aşımı gözcüsü) hiçbir kullanıcı bağlamı olmadan çalışır, filtreye
    /// bırakılsaydı bir kullanıcının görev bildirimi herkesin kanalına düşerdi.
    /// </remarks>
    /// <param name="ownerUserId">Kanal sahibi; kullanıcısız kurulumda <see langword="null"/>.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationChannelConfig>> GetEnabledForOwnerAsync(
        Guid? ownerUserId,
        CancellationToken cancellationToken = default);

    /// <summary>Belirli bir kanalın yapılandırmalarını döner.</summary>
    /// <param name="channel">Kanal.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationChannelConfig>> GetByChannelAsync(
        NotificationChannel channel,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tüm kullanıcıların kayıtlı telefonlarını izlenen varlıklar olarak döner. Sahiplik
    /// filtresini atlar; yalnızca bir telefonun hesap değiştirdiğini anlamak için kullanılır.
    /// </summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationChannelConfig>> ListDevicesForAllOwnersAsync(
        CancellationToken cancellationToken = default);
}
