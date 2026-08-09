using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>
/// Görev durumundan okunabilir bildirim metni üretir. Saf fonksiyondur, birim testi kolaydır.
/// </summary>
public interface ITaskNotificationComposer
{
    /// <summary>Görevin güncel hâline göre bildirim taslağı üretir.</summary>
    /// <param name="task">Kaynak görev.</param>
    /// <param name="previousStatus">Geçiş öncesi durum (varsa).</param>
    /// <param name="tokenUsage">
    /// Gün ve hafta token toplamları. Verilirse bildirime iki satır eklenir. Composer'ın
    /// saf kalması için veri dışarıdan geçirilir; kendisi depoya gitmez.
    /// </param>
    NotificationDraft Compose(
        TaskRun task,
        TaskRunStatus? previousStatus = null,
        TokenUsageSummary? tokenUsage = null);
}
