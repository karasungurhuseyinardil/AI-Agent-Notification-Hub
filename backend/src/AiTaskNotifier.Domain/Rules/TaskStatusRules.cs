using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Domain.Rules;

/// <summary>
/// Görev durum makinesinin tek doğruluk kaynağı. Uygulama ve API katmanı bu kuralları
/// kopyalamaz; her zaman buraya sorar.
/// </summary>
public static class TaskStatusRules
{
    private static readonly TaskRunStatus[] TerminalStatuses =
    [
        TaskRunStatus.Succeeded,
        TaskRunStatus.Failed,
        TaskRunStatus.Cancelled,
        TaskRunStatus.TimedOut,
    ];

    /// <summary>Terminal (bir daha değişemeyecek) durumların listesi.</summary>
    public static IReadOnlyList<TaskRunStatus> Terminal => TerminalStatuses;

    /// <summary>Durumun terminal olup olmadığını söyler.</summary>
    /// <param name="status">İncelenecek durum.</param>
    public static bool IsTerminal(TaskRunStatus status) => Array.IndexOf(TerminalStatuses, status) >= 0;

    /// <summary>Durumun "çalışıyor" ailesinden olup olmadığını söyler.</summary>
    /// <param name="status">İncelenecek durum.</param>
    public static bool IsActive(TaskRunStatus status) => status is
        TaskRunStatus.Running or
        TaskRunStatus.BuildRunning or
        TaskRunStatus.TestsRunning;

    /// <summary>Görevin bittiğini ama başarısız olduğunu söyler.</summary>
    /// <param name="status">İncelenecek durum.</param>
    public static bool IsFailure(TaskRunStatus status) => status is
        TaskRunStatus.Failed or
        TaskRunStatus.TimedOut;

    /// <summary>
    /// Geçişin geçerli olup olmadığını söyler.
    /// Kurallar: terminal durumdan çıkış yok; <see cref="TaskRunStatus.Pending"/>'e geri dönüş yok;
    /// aynı duruma geçiş idempotent kabul edilir.
    /// </summary>
    /// <param name="from">Mevcut durum.</param>
    /// <param name="to">Hedef durum.</param>
    public static bool CanTransition(TaskRunStatus from, TaskRunStatus to)
    {
        if (from == to)
        {
            return true;
        }

        if (IsTerminal(from))
        {
            return false;
        }

        if (to == TaskRunStatus.Pending)
        {
            return false;
        }

        return true;
    }
}
