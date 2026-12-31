using AiTaskNotifier.Application.Abstractions.Dashboard;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Pricing;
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
    private readonly ITokenCostCalculator _costs;

    /// <summary>Yeni bir <see cref="TokenUsageReader"/> oluşturur.</summary>
    /// <param name="tasks">Görev deposu.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="costs">Maliyet hesaplayıcı.</param>
    public TokenUsageReader(ITaskRunRepository tasks, IDateTimeProvider clock, ITokenCostCalculator costs)
    {
        _tasks = tasks;
        _clock = clock;
        _costs = costs;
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

        var today = await BuildAsync(todayStart, pending, cancellationToken).ConfigureAwait(false);
        var week = await BuildAsync(weekStart, pending, cancellationToken).ConfigureAwait(false);

        return new TokenUsageSummary(today, week);
    }

    /// <summary>Bir pencerenin toplamını ve maliyetini kurar.</summary>
    private async Task<TokenUsageTotals> BuildAsync(
        DateTimeOffset windowStart,
        TaskRun? pending,
        CancellationToken cancellationToken)
    {
        // Görev verildiyse (arka plan zaman aşımı dâhil) toplamı yalnızca o görevin sahibine
        // sınırla: arka planda ICurrentActor boş olduğu için genel sorgu filtresi devre dışı
        // kalır ve tüm kullanıcıların tüketimi tek bildirimde birleşirdi.
        var filterByOwner = pending is not null;
        var ownerUserId = pending?.OwnerUserId;

        var totals = await _tasks
            .GetTokenUsageAsync(windowStart, pending?.Id, ownerUserId, filterByOwner, cancellationToken)
            .ConfigureAwait(false);

        var byModel = await _tasks
            .GetTokenUsageByModelAsync(windowStart, pending?.Id, ownerUserId, filterByOwner, cancellationToken)
            .ConfigureAwait(false);

        // Kaydedilmemiş görev iki toplama da aynı koşulla giriyor; biri eklenip diğeri
        // atlanırsa token ile maliyet birbirini tutmaz.
        if (Belongs(pending, windowStart))
        {
            totals = Add(totals, pending!);
            byModel = [.. byModel, ToUsage(pending!)];
        }

        var cost = _costs.CalculateTotal(byModel);

        return totals with { CostUsd = cost.CostUsd, UnpricedTaskCount = cost.UnpricedTaskCount };
    }

    /// <summary>Kaydedilmemiş görev bu pencerede sayılmalı mı.</summary>
    private static bool Belongs(TaskRun? pending, DateTimeOffset windowStart) =>
        pending is not null && pending.TotalTokens is not null && pending.StartedAt >= windowStart;

    /// <summary>Kaydedilmemiş görevin tüketimini toplama ekler.</summary>
    private static TokenUsageTotals Add(TokenUsageTotals totals, TaskRun pending) =>
        totals with
        {
            InputTokens = totals.InputTokens + (pending.InputTokens ?? 0),
            OutputTokens = totals.OutputTokens + (pending.OutputTokens ?? 0),
            CacheCreationTokens = totals.CacheCreationTokens + (pending.CacheCreationTokens ?? 0),
            CacheReadTokens = totals.CacheReadTokens + (pending.CacheReadTokens ?? 0),
            TaskCount = totals.TaskCount + 1,
        };

    /// <summary>Kaydedilmemiş görevi model kırılımına çevirir.</summary>
    private static ModelTokenUsage ToUsage(TaskRun pending) =>
        new(
            pending.AiModel,
            pending.InputTokens ?? 0,
            pending.OutputTokens ?? 0,
            pending.CacheCreationTokens ?? 0,
            pending.CacheReadTokens ?? 0,
            1);
}
