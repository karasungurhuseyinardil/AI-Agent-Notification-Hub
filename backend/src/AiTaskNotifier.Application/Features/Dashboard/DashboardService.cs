using System.Globalization;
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

    /// <summary>Analitik penceresinin varsayılan ve en uzun uzunluğu (gün).</summary>
    private const int DefaultAnalyticsDays = 14;

    private const int MaxAnalyticsDays = 90;

    /// <summary>
    /// Analitik için okunacak en fazla görev. Yoğun bir kurulumda 90 günlük pencere yüz
    /// binlerce satır olabilir; tavan olmadan tek panel isteği süreci belleğe boğardı.
    /// </summary>
    private const int MaxAnalyticsSamples = 20_000;

    /// <summary>Yanıta konacak hata sınıfı sayısı.</summary>
    private const int MaxErrorGroups = 8;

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
        var notificationHealth = await _notifications
            .GetHealthAsync(now.AddHours(-24), cancellationToken)
            .ConfigureAwait(false);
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

    /// <inheritdoc />
    public async Task<TaskAnalyticsResponse> GetAnalyticsAsync(
        int days = 14,
        CancellationToken cancellationToken = default)
    {
        var window = Math.Clamp(days <= 0 ? DefaultAnalyticsDays : days, 1, MaxAnalyticsDays);
        var now = _clock.UtcNow;

        // Pencere gün başına hizalanır: "son 14 gün" derken kastedilen 14 takvim kovası,
        // 336 saat değil. Aksi hâlde ilk ve son kova yarım kalır ve grafik yanıltır.
        var todayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        var fromUtc = todayStart.AddDays(-(window - 1));

        var samples = await _tasks
            .GetOutcomeSamplesAsync(fromUtc, MaxAnalyticsSamples, cancellationToken)
            .ConfigureAwait(false);

        var byDate = samples
            .GroupBy(sample => sample.StartedAt.UtcDateTime.Date)
            .ToDictionary(group => group.Key, group => group.ToList());

        var daily = new List<DailyTaskTrendPoint>(window);

        for (var offset = 0; offset < window; offset++)
        {
            var date = fromUtc.AddDays(offset).UtcDateTime.Date;

            // Görev olmayan gün de listeye giriyor: eksik kovayı grafik "veri yok" diye
            // değil, önceki günle birleşmiş bir çizgi olarak çizerdi.
            daily.Add(byDate.TryGetValue(date, out var bucket)
                ? Summarize(date, bucket)
                : new DailyTaskTrendPoint(FormatDate(date), 0, 0, 0, 0, 0));
        }

        var succeeded = samples.Count(sample => sample.Status == TaskRunStatus.Succeeded);
        var failed = samples.Count(sample => IsFailure(sample.Status));
        var finished = succeeded + failed;

        return new TaskAnalyticsResponse(
            Days: window,
            FromUtc: fromUtc,
            TotalCount: samples.Count,
            SucceededCount: succeeded,
            FailedCount: failed,
            SuccessRate: finished == 0 ? 0 : Math.Round((double)succeeded / finished, 4),
            AverageDurationMs: Average(samples),
            Daily: daily,
            TopErrors: TopErrors(samples),
            GeneratedAt: now);
    }

    private static DailyTaskTrendPoint Summarize(DateTime date, List<TaskOutcomeSample> bucket)
    {
        var succeeded = bucket.Count(sample => sample.Status == TaskRunStatus.Succeeded);
        var failed = bucket.Count(sample => IsFailure(sample.Status));
        var finished = succeeded + failed;

        return new DailyTaskTrendPoint(
            FormatDate(date),
            bucket.Count,
            succeeded,
            failed,
            finished == 0 ? 0 : Math.Round((double)succeeded / finished, 4),
            Average(bucket));
    }

    /// <summary>
    /// Hata sınıflarını sıklığa göre sıralar. Sınıflandırma <see cref="ErrorClassifier"/>
    /// içinde: aynı hatanın her tekrarında değişen yol ve numaralar imzadan düşürülmezse
    /// liste tek seferlik satırlarla dolar.
    /// </summary>
    private static IReadOnlyList<ErrorGroup> TopErrors(IReadOnlyList<TaskOutcomeSample> samples) =>
    [
        .. samples
            .Where(sample => IsFailure(sample.Status))
            .GroupBy(sample => ErrorClassifier.Classify(sample.ErrorMessage))
            .Select(group => new ErrorGroup(
                group.Key,
                group.Count(),
                group.Max(sample => sample.StartedAt),
                ErrorClassifier.Sample(group
                    .OrderByDescending(sample => sample.StartedAt)
                    .First()
                    .ErrorMessage)))
            .OrderByDescending(item => item.Count)
            .ThenByDescending(item => item.LastSeenAt)
            .Take(MaxErrorGroups)
    ];

    /// <summary>Süresi ölçülmüş görevlerin ortalaması; hiç yoksa sıfır.</summary>
    private static long Average(IReadOnlyList<TaskOutcomeSample> samples)
    {
        var measured = samples.Where(sample => sample.DurationMs is not null).ToList();

        return measured.Count == 0
            ? 0
            : (long)Math.Round(measured.Average(sample => (double)sample.DurationMs!.Value));
    }

    private static bool IsFailure(TaskRunStatus status) =>
        status is TaskRunStatus.Failed or TaskRunStatus.TimedOut;

    private static string FormatDate(DateTime date) =>
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static int Count(TaskRunStatistics statistics, TaskRunStatus status) =>
        statistics.CountsByStatus.TryGetValue(status, out var value) ? value : 0;
}
