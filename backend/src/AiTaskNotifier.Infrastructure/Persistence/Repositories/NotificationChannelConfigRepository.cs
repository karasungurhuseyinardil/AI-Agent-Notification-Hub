using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AiTaskNotifier.Infrastructure.Persistence.Repositories;

/// <summary>
/// <see cref="INotificationChannelConfigRepository"/> uygulaması.
/// </summary>
public sealed class NotificationChannelConfigRepository
    : Repository<NotificationChannelConfig>, INotificationChannelConfigRepository
{
    /// <summary>Yeni bir <see cref="NotificationChannelConfigRepository"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    public NotificationChannelConfigRepository(AppDbContext context) : base(context)
    {
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationChannelConfig>> GetEnabledAsync(
        CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .Where(config => config.IsEnabled)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationChannelConfig>> GetEnabledForOwnerAsync(
        Guid? ownerUserId,
        CancellationToken cancellationToken = default)
    {
        var query = Set.AsNoTracking().IgnoreQueryFilters().Where(config => config.IsEnabled);

        // Sahip karşılaştırması iki dala ayrılıyor: null taşıyan bir parametreyle yazılan
        // `config.OwnerUserId == ownerUserId` ifadesi SQL'de `= NULL` olarak çevrilir ve
        // hiçbir satır eşleşmez. Kullanıcısız kurulumda tüm kanallar bu yüzden kaybolurdu.
        query = ownerUserId is null
            ? query.Where(config => config.OwnerUserId == null)
            : query.Where(config => config.OwnerUserId == ownerUserId);

        return await query.ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationChannelConfig>> GetByChannelAsync(
        NotificationChannel channel,
        CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .Where(config => config.Channel == channel)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationChannelConfig>> ListDevicesForAllOwnersAsync(
        CancellationToken cancellationToken = default) =>
        await Set.IgnoreQueryFilters()
            .Where(config => config.Channel == NotificationChannel.MobileApp)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
