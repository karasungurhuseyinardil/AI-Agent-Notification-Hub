using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>
/// Bildirimleri outbox'a yazar. Gerçek gönderim arka plandaki dispatcher'ın işidir;
/// bu arayüz istek yolunu bloklamaz.
/// </summary>
public interface INotificationQueue
{
    /// <summary>
    /// Görev için etkin ve kural eşleşen tüm kanallara bildirim kuyruğa alır.
    /// Kayıtlar eklenir ancak <see cref="Persistence.IUnitOfWork.SaveChangesAsync"/>
    /// çağrılana kadar kalıcı olmaz.
    /// </summary>
    /// <param name="task">Kaynak görev.</param>
    /// <param name="previousStatus">Geçiş öncesi durum.</param>
    /// <param name="force">Kanal tetikleme kurallarını yok say.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Kuyruğa alınan kayıtlar.</returns>
    Task<IReadOnlyList<NotificationRecord>> EnqueueForTaskAsync(
        TaskRun task,
        TaskRunStatus? previousStatus,
        bool force = false,
        CancellationToken cancellationToken = default);

    /// <summary>Serbest içerikli bildirimi belirli bir kanala kuyruğa alır.</summary>
    /// <param name="channel">Hedef kanal.</param>
    /// <param name="draft">Bildirim taslağı.</param>
    /// <param name="taskRunId">İlişkili görev kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<IReadOnlyList<NotificationRecord>> EnqueueAsync(
        NotificationChannel? channel,
        NotificationDraft draft,
        Guid? taskRunId = null,
        CancellationToken cancellationToken = default);
}
