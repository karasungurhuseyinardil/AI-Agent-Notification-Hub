using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AiTaskNotifier.Infrastructure.Persistence.Repositories;

/// <summary>
/// <see cref="ITaskRunRepository"/> uygulaması. Okuma sorguları izlemesiz çalışır.
/// </summary>
public sealed class TaskRunRepository : Repository<TaskRun>, ITaskRunRepository
{
    private static readonly TaskRunStatus[] ActiveStatuses =
    [
        TaskRunStatus.Running,
        TaskRunStatus.BuildRunning,
        TaskRunStatus.TestsRunning,
    ];

    /// <summary>Yeni bir <see cref="TaskRunRepository"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    public TaskRunRepository(AppDbContext context) : base(context)
    {
    }

    /// <inheritdoc />
    public Task<TaskRun?> GetWithHistoryAsync(Guid id, CancellationToken cancellationToken = default) =>
        Set.Include(task => task.StatusHistory)
            .FirstOrDefaultAsync(task => task.Id == id, cancellationToken);

    /// <inheritdoc />
    public Task<TaskRun?> GetByExternalIdAsync(string externalId, CancellationToken cancellationToken = default) =>
        Set.Include(task => task.StatusHistory)
            .FirstOrDefaultAsync(task => task.ExternalId == externalId, cancellationToken);

    /// <inheritdoc />
    public async Task<PagedResult<TaskRun>> QueryAsync(
        TaskRunQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var source = Set.AsNoTracking().AsQueryable();

        if (query.Status is { } status)
        {
            source = source.Where(task => task.Status == status);
        }

        if (query.Kind is { } kind)
        {
            source = source.Where(task => task.Kind == kind);
        }

        if (query.OnlyActive == true)
        {
            source = source.Where(task => ActiveStatuses.Contains(task.Status));
        }

        if (!string.IsNullOrWhiteSpace(query.Project))
        {
            source = source.Where(task => task.Project == query.Project);
        }

        if (!string.IsNullOrWhiteSpace(query.Branch))
        {
            source = source.Where(task => task.Branch == query.Branch);
        }

        if (!string.IsNullOrWhiteSpace(query.AgentName))
        {
            source = source.Where(task => task.AgentName == query.AgentName);
        }

        if (!string.IsNullOrWhiteSpace(query.ExternalId))
        {
            source = source.Where(task => task.ExternalId == query.ExternalId);
        }

        if (query.From is { } from)
        {
            source = source.Where(task => task.StartedAt >= from);
        }

        if (query.To is { } to)
        {
            source = source.Where(task => task.StartedAt <= to);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{EscapeLike(query.Search.Trim())}%";

            // PostgreSQL'de LIKE büyük/küçük harfe duyarlıdır, SQLite'ta ASCII için değildir.
            // İki veritabanında tutarlı arama için Postgres'te ILIKE kullanılır.
            if (Context.Database.IsNpgsql())
            {
                source = source.Where(task =>
                    EF.Functions.ILike(task.Title, pattern, "\\") ||
                    (task.Description != null && EF.Functions.ILike(task.Description, pattern, "\\")) ||
                    (task.ErrorMessage != null && EF.Functions.ILike(task.ErrorMessage, pattern, "\\")));
            }
            else
            {
                source = source.Where(task =>
                    EF.Functions.Like(task.Title, pattern, "\\") ||
                    (task.Description != null && EF.Functions.Like(task.Description, pattern, "\\")) ||
                    (task.ErrorMessage != null && EF.Functions.Like(task.ErrorMessage, pattern, "\\")));
            }
        }

        var total = await source.CountAsync(cancellationToken).ConfigureAwait(false);

        var items = await source
            .OrderByDescending(task => task.StartedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<TaskRun>(items, query.Page, query.PageSize, total);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskRun>> GetRecentAsync(int count, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .OrderByDescending(task => task.StartedAt)
            .Take(count)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<TaskRunStatistics> GetStatisticsAsync(
        DateTimeOffset todayStartUtc,
        CancellationToken cancellationToken = default)
    {
        var grouped = await Set.AsNoTracking()
            .GroupBy(task => task.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var todayCount = await Set.AsNoTracking()
            .CountAsync(task => task.StartedAt >= todayStartUtc, cancellationToken)
            .ConfigureAwait(false);

        var durationTotals = await Set.AsNoTracking()
            .Where(task => task.DurationMs != null)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Total = group.Sum(task => task.DurationMs!.Value),
                Count = group.Count(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return new TaskRunStatistics(
            grouped.ToDictionary(item => item.Status, item => item.Count),
            grouped.Sum(item => item.Count),
            todayCount,
            durationTotals?.Total ?? 0,
            durationTotals?.Count ?? 0);
    }

    /// <inheritdoc />
    public async Task<TokenUsageTotals> GetTokenUsageAsync(
        DateTimeOffset fromUtc,
        Guid? excludeTaskId = null,
        Guid? ownerUserId = null,
        bool filterByOwner = false,
        CancellationToken cancellationToken = default)
    {
        // Hiç token bildirilmemiş görevler toplamı bozmaz ama TaskCount'u şişirir; token
        // taşımayan kayıtlar pencerenin dışında bırakılıyor.
        var baseQuery = filterByOwner
            ? Set.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(task => ownerUserId == null ? task.OwnerUserId == null : task.OwnerUserId == ownerUserId)
            : Set.AsNoTracking();

        var window = baseQuery
            .Where(task => task.StartedAt >= fromUtc)
            .Where(task => excludeTaskId == null || task.Id != excludeTaskId)
            .Where(task => task.InputTokens != null
                           || task.OutputTokens != null
                           || task.CacheCreationTokens != null
                           || task.CacheReadTokens != null);

        var totals = await window
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Input = group.Sum(task => task.InputTokens ?? 0),
                Output = group.Sum(task => task.OutputTokens ?? 0),
                CacheCreation = group.Sum(task => task.CacheCreationTokens ?? 0),
                CacheRead = group.Sum(task => task.CacheReadTokens ?? 0),
                Count = group.Count(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return totals is null
            ? TokenUsageTotals.Empty
            : new TokenUsageTotals(totals.Input, totals.Output, totals.CacheCreation, totals.CacheRead, totals.Count);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ModelTokenUsage>> GetTokenUsageByModelAsync(
        DateTimeOffset fromUtc,
        Guid? excludeTaskId = null,
        Guid? ownerUserId = null,
        bool filterByOwner = false,
        CancellationToken cancellationToken = default)
    {
        // Pencere GetTokenUsageAsync ile birebir aynı; iki ekran birbirini yalanlamasın.
        var baseQuery = filterByOwner
            ? Set.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(task => ownerUserId == null ? task.OwnerUserId == null : task.OwnerUserId == ownerUserId)
            : Set.AsNoTracking();

        var window = baseQuery
            .Where(task => task.StartedAt >= fromUtc)
            .Where(task => excludeTaskId == null || task.Id != excludeTaskId)
            .Where(task => task.InputTokens != null
                           || task.OutputTokens != null
                           || task.CacheCreationTokens != null
                           || task.CacheReadTokens != null);

        var rows = await window
            .GroupBy(task => task.AiModel)
            .Select(group => new ModelTokenUsage(
                group.Key,
                group.Sum(task => task.InputTokens ?? 0),
                group.Sum(task => task.OutputTokens ?? 0),
                group.Sum(task => task.CacheCreationTokens ?? 0),
                group.Sum(task => task.CacheReadTokens ?? 0),
                group.Count()))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskOutcomeSample>> GetOutcomeSamplesAsync(
        DateTimeOffset fromUtc,
        int maxSamples,
        CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking()
            .Where(task => task.StartedAt >= fromUtc)
            .OrderByDescending(task => task.StartedAt)
            .Take(Math.Max(1, maxSamples))
            .Select(task => new TaskOutcomeSample(
                task.StartedAt,
                task.Status,
                task.DurationMs,
                task.ErrorMessage))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public Task<TaskRun?> GetLongestAsync(CancellationToken cancellationToken = default) =>
        Set.AsNoTracking()
            .Where(task => task.DurationMs != null)
            .OrderByDescending(task => task.DurationMs)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public Task<TaskRun?> GetLatestFailureAsync(CancellationToken cancellationToken = default) =>
        Set.AsNoTracking()
            .Where(task => task.Status == TaskRunStatus.Failed || task.Status == TaskRunStatus.TimedOut)
            .OrderByDescending(task => task.CompletedAt ?? task.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskRun>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await Set
            .Include(task => task.StatusHistory)
            .Where(task => ActiveStatuses.Contains(task.Status))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskLog>> GetLogsAsync(
        Guid taskRunId,
        int limit,
        CancellationToken cancellationToken = default) =>
        await Context.TaskLogs.AsNoTracking()
            .Where(log => log.TaskRunId == taskRunId)
            .OrderBy(log => log.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskStatusHistory>> GetHistoryAsync(
        Guid taskRunId,
        CancellationToken cancellationToken = default) =>
        await Context.TaskStatusHistory.AsNoTracking()
            .Where(history => history.TaskRunId == taskRunId)
            .OrderBy(history => history.OccurredAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task AddLogAsync(TaskLog log, CancellationToken cancellationToken = default) =>
        await Context.TaskLogs.AddAsync(log, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task AddStatusHistoryAsync(
        TaskStatusHistory history,
        CancellationToken cancellationToken = default) =>
        await Context.TaskStatusHistory.AddAsync(history, cancellationToken).ConfigureAwait(false);

    /// <summary>LIKE joker karakterlerini ters eğik çizgiyle kaçırır.</summary>
    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("%", "\\%", StringComparison.Ordinal)
             .Replace("_", "\\_", StringComparison.Ordinal);
}
