using AiTaskNotifier.Application.Abstractions.Dashboard;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Mapping;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Features.Dashboard;

/// <summary>
/// Dashboard istatistiklerini üretir. Sayaçlar veritabanında hesaplanır;
/// bellek içinde tam tablo taranmaz.
/// </summary>
public sealed class DashboardService : IDashboardService
{
    private const int MaxRecentCount = 200;

    private readonly ITaskRunRepository _tasks;
    private readonly INotificationRepository _notifications;
    private readonly ITokenUsageReader _tokenUsage;
    private readonly IDateTimeProvider _clock;

    /// <summary>Yeni bir <see cref="DashboardService"/> oluşturur.</summary>
    /// <param name="tasks">Görev deposu.</param>
    /// <param name="notifications">Bildirim deposu.</param>
    /// <param name="tokenUsage">Token tüketimi okuyucusu.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    public DashboardService(
        ITaskRunRepository tasks,
        INotificationRepository notifications,
        ITokenUsageReader tokenUsage,
        IDateTimeProvider clock)
    {
        _tasks = tasks;
        _notifications = notifications;
        _tokenUsage = tokenUsage;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<DashboardStatsResponse> GetStatsAsync(
        int recentCount = 100,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var todayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        var limit = recentCount <= 0 ? 100 : Math.Min(recentCount, MaxRecentCount);

        var statistics = await _tasks.GetStatisticsAsync(todayStart, cancellationToken).ConfigureAwait(false);
        var recent = await _tasks.GetRecentAsync(limit, cancellationToken).ConfigureAwait(false);
        var longest = await _tasks.GetLongestAsync(cancellationToken).ConfigureAwait(false);
        var latestFailure = await _tasks.GetLatestFailureAsync(cancellationToken).ConfigureAwait(false);
        var notificationHealth = await _notifications.GetHealthAsync(cancellationToken).ConfigureAwait(false);
        var tokenUsage = await _tokenUsage
            .GetSummaryAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var succeeded = Count(statistics, TaskRunStatus.Succeeded);
        var failed = Count(statistics, TaskRunStatus.Failed) + Count(statistics, TaskRunStatus.TimedOut);
        var finished = succeeded + failed;

        var active = Count(statistics, TaskRunStatus.Running)
                     + Count(statistics, TaskRunStatus.BuildRunning)
                     + Count(statistics, TaskRunStatus.TestsRunning);

        return new DashboardStatsResponse(
            ActiveCount: active,
            PendingCount: Count(statistics, TaskRunStatus.Pending),
            WaitingCount: Count(statistics, TaskRunStatus.Waiting),
            SucceededCount: succeeded,
            FailedCount: failed,
            CancelledCount: Count(statistics, TaskRunStatus.Cancelled),
            TotalCount: statistics.TotalCount,
            TodayCount: statistics.TodayCount,
            TotalDurationMs: statistics.TotalDurationMs,
            AverageDurationMs: statistics.CompletedCount == 0
                ? 0
                : statistics.TotalDurationMs / statistics.CompletedCount,
            SuccessRate: finished == 0 ? 0 : Math.Round((double)succeeded / finished, 4),
            LongestTask: longest?.ToSummary(),
            LatestFailure: latestFailure?.ToSummary(),
            RecentTasks: [.. recent.Select(task => task.ToSummary())],
            Notifications: notificationHealth,
            TokenUsage: tokenUsage,
            GeneratedAt: now);
    }

    private static int Count(TaskRunStatistics statistics, TaskRunStatus status) =>
        statistics.CountsByStatus.TryGetValue(status, out var value) ? value : 0;
}
