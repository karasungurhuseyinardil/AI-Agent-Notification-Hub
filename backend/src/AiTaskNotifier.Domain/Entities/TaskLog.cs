using AiTaskNotifier.Domain.Common;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// Bir göreve iliştirilmiş tek log satırı.
/// </summary>
public sealed class TaskLog : BaseEntity
{
    /// <summary>Bağlı olduğu görevin kimliği.</summary>
    public Guid TaskRunId { get; set; }

    /// <summary>Bağlı olduğu görev.</summary>
    public TaskRun? TaskRun { get; set; }

    /// <summary>Log seviyesi.</summary>
    public TaskLogLevel Level { get; set; } = TaskLogLevel.Information;

    /// <summary>Log içeriği.</summary>
    public required string Message { get; set; }

    /// <summary>Logu üreten bileşen (ör. "dotnet build").</summary>
    public string? Source { get; set; }

    /// <summary>Yazım anı (UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
