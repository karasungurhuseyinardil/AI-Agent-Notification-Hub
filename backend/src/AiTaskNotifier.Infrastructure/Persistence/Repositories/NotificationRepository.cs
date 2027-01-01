using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AiTaskNotifier.Infrastructure.Persistence.Repositories;

/// <summary>
/// <see cref="INotificationRepository"/> uygulaması.
/// </summary>
public sealed class NotificationRepository : Repository<NotificationRecord>, INotificationRepository
{
    /// <summary>Yeni bir <see cref="NotificationRepository"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    public NotificationRepository(AppDbContext context) : base(context)
    {
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationRecord>> GetDueAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken = default) =>
        await Set
            .Include(record => record.ChannelConfig)
            .Where(record => record.Status == NotificationDeliveryStatus.Pending &&
                             (record.NextAttemptAt == null || record.NextAttemptAt <= now))
            .OrderBy(record => record.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationRecord>> ListByTaskAsync(
        Guid taskRunId,
        CancellationToken cancellationToken = default) =>
        await Set
            // Kanal yapılandırması da gelmeli: görev silinirken gönderilmiş bildirim
            // sağlayıcıdan geri çekiliyor ve bunun için hedef ayarları (ntfy sunucusu,
            // konu) gerekiyor.
            .Include(record => record.ChannelConfig)
            .Where(record => record.TaskRunId == taskRunId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<PagedResult<NotificationRecord>> QueryAsync(
        NotificationQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var source = Set.AsNoTracking().AsQueryable();

        if (query.Channel is { } channel)
        {
            source = source.Where(record => record.Channel == channel);
        }

        if (query.Status is { } status)
        {
            source = source.Where(record => record.Status == status);
        }

        if (query.TaskRunId is { } taskRunId)
        {
            source = source.Where(record => record.TaskRunId == taskRunId);
        }

        var total = await source.CountAsync(cancellationToken).ConfigureAwait(false);

        var items = await source
            .OrderByDescending(record => record.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<NotificationRecord>(items, query.Page, query.PageSize, total);
    }

    /// <inheritdoc />
    public async Task<NotificationHealth> GetHealthAsync(
        DateTimeOffset recentSince,
        CancellationToken cancellationToken = default)
    {
        var grouped = await Set.AsNoTracking()
            .GroupBy(record => record.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var lastSentAt = await Set.AsNoTracking()
            .Where(record => record.SentAt != null)
            .OrderByDescending(record => record.SentAt)
            .Select(record => record.SentAt)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var lastError = await Set.AsNoTracking()
            .Where(record => record.LastError != null)
            .OrderByDescending(record => record.UpdatedAt ?? record.CreatedAt)
            .Select(record => record.LastError)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var recentlyFailed = Set.AsNoTracking()
            .Where(record => record.Status == NotificationDeliveryStatus.Failed && record.CreatedAt >= recentSince);

        var recentlyFailedCount = await recentlyFailed.CountAsync(cancellationToken).ConfigureAwait(false);

        var recentError = recentlyFailedCount == 0
            ? null
            : await recentlyFailed
                .OrderByDescending(record => record.CreatedAt)
                .Select(record => record.LastError)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

        int Count(NotificationDeliveryStatus status) =>
            grouped.FirstOrDefault(item => item.Status == status)?.Count ?? 0;

        return new NotificationHealth(
            Count(NotificationDeliveryStatus.Pending),
            Count(NotificationDeliveryStatus.Sent),
            Count(NotificationDeliveryStatus.Failed),
            lastSentAt,
            lastError,
            recentlyFailedCount,
            recentError);
    }
}
