using AiTaskNotifier.Application.Abstractions.Dashboard;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Features.Dashboard;

/// <inheritdoc cref="ITokenUsageReader" />
public sealed class TokenUsageReader : ITokenUsageReader
{
    /// <summary>Haftalık pencerenin uzunluğu.</summary>
    private const int WeekDays = 7;

    private readonly ITaskRunRepository _tasks;
    private readonly IDateTimeProvider _clock;

    /// <summary>Yeni bir <see cref="TokenUsageReader"/> oluşturur.</summary>
    /// <param name="tasks">Görev deposu.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    public TokenUsageReader(ITaskRunRepository tasks, IDateTimeProvider clock)
    {
        _tasks = tasks;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<TokenUsageSummary> GetSummaryAsync(
        TaskRun? pending = null,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;

        // "Bugün" UTC takvim günüdür — dashboard'daki TodayCount ile aynı pencere olsun ki
        // iki ekran birbirini yalanlamasın. "Hafta" ise takvim haftası değil, son 7 günün
        // kayan penceresi: pazartesi sabahı sayacın sıfırlanması istenmiyor.
        var todayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        var weekStart = now.AddDays(-WeekDays);

        var today = await _tasks.GetTokenUsageAsync(todayStart, pending?.Id, cancellationToken)
            .ConfigureAwait(false);

        var week = await _tasks.GetTokenUsageAsync(weekStart, pending?.Id, cancellationToken)
            .ConfigureAwait(false);

        return new TokenUsageSummary(
            Add(today, pending, todayStart),
            Add(week, pending, weekStart));
    }

    /// <summary>Kaydedilmemiş görevin tüketimini, penceresine giriyorsa toplama ekler.</summary>
    private static TokenUsageTotals Add(TokenUsageTotals totals, TaskRun? pending, DateTimeOffset windowStart)
    {
        if (pending is null || pending.TotalTokens is null || pending.StartedAt < windowStart)
        {
            return totals;
        }

        return new TokenUsageTotals(
            totals.InputTokens + (pending.InputTokens ?? 0),
            totals.OutputTokens + (pending.OutputTokens ?? 0),
            totals.CacheCreationTokens + (pending.CacheCreationTokens ?? 0),
            totals.CacheReadTokens + (pending.CacheReadTokens ?? 0),
            totals.TaskCount + 1);
    }
}
