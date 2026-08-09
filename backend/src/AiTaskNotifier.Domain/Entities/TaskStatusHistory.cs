using AiTaskNotifier.Domain.Common;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// Tek bir durum geçişinin kaydı. Aşama bazlı süre analitiğinin veri kaynağı.
/// </summary>
public sealed class TaskStatusHistory : BaseEntity
{
    /// <summary>Bağlı olduğu görevin kimliği.</summary>
    public Guid TaskRunId { get; set; }

    /// <summary>Bağlı olduğu görev.</summary>
    public TaskRun? TaskRun { get; set; }

    /// <summary>Geçiş öncesi durum.</summary>
    public TaskRunStatus FromStatus { get; set; }

    /// <summary>Geçiş sonrası durum.</summary>
    public TaskRunStatus ToStatus { get; set; }

    /// <summary>Geçişe iliştirilen not.</summary>
    public string? Note { get; set; }

    /// <summary>Geçiş anı (UTC).</summary>
    public DateTimeOffset OccurredAt { get; set; }

    /// <summary>Önceki durumda geçirilen süre (milisaniye).</summary>
    public long DurationInPreviousStatusMs { get; set; }
}
