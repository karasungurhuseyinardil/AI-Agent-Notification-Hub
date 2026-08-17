using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Mapping;

/// <summary>
/// Görev varlıklarını dış temsillere çevirir. Elle yazılmıştır: derleyici doğrular,
/// hata ayıklanabilir, çalışma zamanı sürprizi yoktur.
/// </summary>
public static class TaskRunMappings
{
    /// <summary>Görevi liste temsiline çevirir.</summary>
    /// <param name="task">Kaynak görev.</param>
    public static TaskRunSummaryResponse ToSummary(this TaskRun task) => new(
        task.Id,
        task.Title,
        task.Kind,
        task.Status,
        task.Priority,
        task.Project,
        task.Branch,
        task.MachineName,
        task.AgentName,
        task.StartedAt,
        task.CompletedAt,
        task.DurationMs,
        task.IsTerminal,
        task.InterruptedByUser,
        task.ErrorMessage);

    /// <summary>Görevi ayrıntı temsiline çevirir.</summary>
    /// <param name="task">Kaynak görev.</param>
    /// <param name="history">Durum geçmişi; verilmezse görevin kendi koleksiyonu kullanılır.</param>
    public static TaskRunDetailResponse ToDetail(
        this TaskRun task,
        IReadOnlyList<TaskStatusHistory>? history = null)
    {
        var entries = history ?? [.. task.StatusHistory.OrderBy(entry => entry.OccurredAt)];
        var metadata = JsonDictionary.Deserialize(task.MetadataJson);

        metadata.TryGetValue(RepositoryLinks.RemoteUrlMetadataKey, out var remoteUrl);
        metadata.TryGetValue(RepositoryLinks.PullRequestMetadataKey, out var pullRequest);

        return new TaskRunDetailResponse(
            task.Id,
            task.Title,
            task.Description,
            task.Kind,
            task.Status,
            task.Priority,
            task.ExternalId,
            task.Project,
            task.Branch,
            task.CommitSha,
            task.MachineName,
            task.AgentName,
            task.AiModel,
            task.PromptName,
            task.StartedAt,
            task.CompletedAt,
            task.DurationMs,
            task.LastHeartbeatAt,
            task.TimeoutMinutes,
            task.Summary,
            task.InterruptedByUser,
            task.ErrorMessage,
            task.ErrorFile,
            task.ErrorLine,
            task.ChangedFileCount,
            task.TestsPassed,
            task.TestsTotal,
            task.InputTokens,
            task.OutputTokens,
            task.CacheCreationTokens,
            task.CacheReadTokens,
            task.TotalTokens,
            task.CostUsd,
            metadata.Count == 0 ? null : metadata,
            task.IsTerminal,
            task.CreatedAt,
            task.UpdatedAt,
            [.. entries.Select(ToResponse)],
            RepositoryLinks.WebUrl(remoteUrl),
            RepositoryLinks.CommitUrl(remoteUrl, task.CommitSha),
            RepositoryLinks.BranchUrl(remoteUrl, task.Branch),
            RepositoryLinks.PullRequestUrl(remoteUrl, pullRequest));
    }

    /// <summary>Durum geçişini dış temsile çevirir.</summary>
    /// <param name="history">Kaynak geçiş.</param>
    public static TaskStatusHistoryResponse ToResponse(this TaskStatusHistory history) => new(
        history.FromStatus,
        history.ToStatus,
        history.Note,
        history.OccurredAt,
        history.DurationInPreviousStatusMs);

    /// <summary>Log satırını dış temsile çevirir.</summary>
    /// <param name="log">Kaynak log.</param>
    public static TaskLogResponse ToResponse(this TaskLog log) => new(
        log.Id,
        log.Level,
        log.Message,
        log.Source,
        log.CreatedAt);
}
