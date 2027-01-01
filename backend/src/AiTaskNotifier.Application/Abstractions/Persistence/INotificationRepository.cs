using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Abstractions.Persistence;

/// <summary>
/// Bildirim outbox kayıtlarına erişim.
/// </summary>
public interface INotificationRepository : IRepository<NotificationRecord>
{
    /// <summary>
    /// Gönderilmeyi bekleyen kayıtları getirir. Geri çekilme zamanı gelmemiş olanlar hariç tutulur.
    /// </summary>
    /// <param name="now">Şu anki UTC zaman.</param>
    /// <param name="batchSize">En fazla kaç kayıt döneceği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationRecord>> GetDueAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Bir göreve ait tüm bildirim kayıtlarını izlenir (tracked) hâlde getirir.
    /// Görev silinirken kayıtların da silinebilmesi için kullanılır.
    /// </summary>
    /// <param name="taskRunId">Görev kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationRecord>> ListByTaskAsync(
        Guid taskRunId,
        CancellationToken cancellationToken = default);

    /// <summary>Filtreli ve sayfalı bildirim geçmişi döner.</summary>
    /// <param name="query">Filtre ve sayfalama parametreleri.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<PagedResult<NotificationRecord>> QueryAsync(
        NotificationQueryParameters query,
        CancellationToken cancellationToken = default);

    /// <summary>Duruma göre bildirim sayılarını döner.</summary>
    /// <param name="recentSince">"Yakın zamanda" sayılan pencerenin başlangıcı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<NotificationHealth> GetHealthAsync(DateTimeOffset recentSince, CancellationToken cancellationToken = default);
}
