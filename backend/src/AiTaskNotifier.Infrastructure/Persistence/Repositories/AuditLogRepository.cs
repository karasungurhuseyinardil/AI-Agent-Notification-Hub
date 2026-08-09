using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiTaskNotifier.Infrastructure.Persistence.Repositories;

/// <summary>
/// <see cref="IAuditLogRepository"/> uygulaması.
/// </summary>
public sealed class AuditLogRepository : Repository<AuditLog>, IAuditLogRepository
{
    /// <summary>Yeni bir <see cref="AuditLogRepository"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    public AuditLogRepository(AppDbContext context) : base(context)
    {
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AuditLog>> GetRecentAsync(
        int count,
        CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .OrderByDescending(log => log.CreatedAt)
            .Take(count)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
