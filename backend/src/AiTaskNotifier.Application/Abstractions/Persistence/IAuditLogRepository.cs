using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// Denetim kayıtlarına erişim.
/// </summary>
public interface IAuditLogRepository : IRepository<AuditLog>
{
    /// <summary>En son denetim kayıtlarını döner.</summary>
    /// <param name="count">Getirilecek kayıt sayısı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count, CancellationToken cancellationToken = default);
}
