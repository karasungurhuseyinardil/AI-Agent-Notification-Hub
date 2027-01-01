using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Pricing;
using AiTaskNotifier.Application.Abstractions.Realtime;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Application.Mapping;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Application.Features.TaskRuns;

/// <summary>
/// Görev kullanım senaryolarının tek uygulaması.
/// <para>
/// Bildirim gönderimi burada yapılmaz; yalnızca outbox'a yazılır. Bu sayede
/// <c>POST /status</c> çağrısı ntfy'ın yanıt süresine bağımlı kalmaz.
/// </para>
/// </summary>
public sealed class TaskRunService : ITaskRunService
{
    private readonly ITaskRunRepository _tasks;
    private readonly INotificationQueue _notifications;
    private readonly INotificationRepository _notificationRecords;
    private readonly INotificationProviderResolver _providers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditRecorder _audit;
    private readonly ITokenCostCalculator _costs;
    private readonly ITaskEventStream _events;
    private readonly ICurrentActor _actor;
    private readonly ILogger<TaskRunService> _logger;

    /// <summary>Yeni bir <see cref="TaskRunService"/> oluşturur.</summary>
    /// <param name="tasks">Görev deposu.</param>
    /// <param name="notifications">Bildirim kuyruğu.</param>
    /// <param name="notificationRecords">Bildirim outbox deposu.</param>
    /// <param name="providers">Bildirim sağlayıcı çözümleyici (silmede geri çekme için).</param>
    /// <param name="unitOfWork">İş birimi.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="audit">Denetim kaydedici.</param>
    /// <param name="costs">Token maliyeti hesaplayıcı.</param>
    /// <param name="events">Panele canlı olay yayını.</param>
    /// <param name="actor">İsteği yapan taraf; yeni görevin sahibi buradan yazılır.</param>
    /// <param name="logger">Günlükçü.</param>
    public TaskRunService(
        ITaskRunRepository tasks,
        INotificationQueue notifications,
        INotificationRepository notificationRecords,
        INotificationProviderResolver providers,
        IUnitOfWork unitOfWork,
        IDateTimeProvider clock,
        IAuditRecorder audit,
        ITokenCostCalculator costs,
        ITaskEventStream events,
        ICurrentActor actor,
        ILogger<TaskRunService> logger)
    {
        _tasks = tasks;
        _notifications = notifications;
        _notificationRecords = notificationRecords;
        _providers = providers;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _audit = audit;
        _costs = costs;
        _events = events;
        _actor = actor;
        _logger = logger;
    }

    /// <summary>
    /// Değişikliği açık panellere duyurur. Her zaman <c>SaveChanges</c>'ten sonra çağrılır:
    /// önce duyurulsaydı, kaydı yazamayan bir istek panele olmayan bir değişikliği
    /// gösterirdi.
    /// </summary>
    /// <param name="task">Değişen görev.</param>
    /// <param name="type">Olay türü.</param>
    private void PublishEvent(TaskRun task, string type) =>
        _events.Publish(new TaskEvent(type, task.Id, task.OwnerUserId, task.ToSummary(), _clock.UtcNow));

    /// <summary>
    /// Görevin maliyetini tazeler. Çağıran bir rakam bildirdiyse o kazanır; bildirmediyse
    /// maliyet token sayaçlarından türetilir — agent'ların çoğu fiyat tablosunu bilmez ve
    /// hesabı her istemcide ayrı yapmak, aynı görevi farklı fiyatlarla gösterirdi.
    /// Modeli fiyat tablosunda olmayan görevin maliyeti boş kalır.
    /// </summary>
    /// <param name="task">Güncellenen görev.</param>
    /// <param name="reported">İstekte bildirilen maliyet.</param>
    private void ApplyCost(TaskRun task, decimal? reported)
    {
        if (reported is not null)
        {
            task.CostUsd = reported;
            return;
        }

        if (task.TotalTokens is null)
        {
            return;
        }

        var usage = new ModelTokenUsage(
            task.AiModel,
            task.InputTokens ?? 0,
            task.OutputTokens ?? 0,
            task.CacheCreationTokens ?? 0,
            task.CacheReadTokens ?? 0,
            1);

        task.CostUsd = _costs.Calculate(usage) ?? task.CostUsd;
    }

    /// <summary>
    /// Olayın işleneceği an. Geç ulaşan olay kendi zamanıyla yazılır, yoksa görevin süresi
    /// bekleme kadar uzun görünürdü. Zaman geriye akmaz: görevin son sinyalinden eskisi ve
    /// saati ileri olan istemcinin gelecekteki anı sınıra çekilir.
    /// </summary>
    private DateTimeOffset ResolveMoment(DateTimeOffset? occurredAt, DateTimeOffset? notBefore = null)
    {
        var now = _clock.UtcNow;

        if (occurredAt is null || occurredAt > now)
        {
            return now;
        }

        return occurredAt < notBefore ? notBefore.Value : occurredAt.Value.ToUniversalTime();
    }

    /// <inheritdoc />
    public async Task<TaskRunDetailResponse> CreateAsync(
        CreateTaskRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Sırlar kaydedilmeden maskelenir: başlık bildirimle sunucunun dışına çıkıyor.
        request = request with
        {
            Title = SecretRedactor.Redact(request.Title)!,
            Description = SecretRedactor.Redact(request.Description),
            Metadata = SecretRedactor.Redact(request.Metadata),
        };

        var normalizedExternalId = string.IsNullOrWhiteSpace(request.ExternalId)
            ? null
            : request.ExternalId.Trim();

        if (normalizedExternalId is not null)
        {
            var existing = await _tasks
                .GetByExternalIdAsync(normalizedExternalId, cancellationToken)
                .ConfigureAwait(false);

            if (existing is not null)
            {
                _logger.LogInformation(
                    "ExternalId {ExternalId} zaten var; mevcut görev {TaskRunId} döndürülüyor.",
                    normalizedExternalId,
                    existing.Id);

                return existing.ToDetail();
            }
        }

        var now = ResolveMoment(request.OccurredAt);

        var task = new TaskRun
        {
            Title = request.Title.Trim(),
            Description = request.Description,
            Kind = request.Kind ?? TaskKind.Other,
            Priority = request.Priority ?? NotificationPriority.Default,
            ExternalId = normalizedExternalId,
            Project = request.Project,
            Branch = request.Branch,
            CommitSha = request.CommitSha,
            MachineName = request.MachineName,
            AgentName = request.AgentName,
            AiModel = request.AiModel,
            PromptName = request.PromptName,
            MetadataJson = JsonDictionary.Serialize(request.Metadata),
            TimeoutMinutes = request.TimeoutMinutes,
            StartedAt = now,
            LastHeartbeatAt = now,

            // Sahip burada yazılıyor, SaveChanges'in damgasını beklemeden: açılış bildirimi
            // kayıt yazılmadan önce kuyruğa alınıyor ve kanallar görevin sahibine göre
            // seçiliyor. Alan o an boş kalırsa sorgu sahipsiz kanalları arar, kullanıcının
            // kendi kanalı hiç eşleşmez ve "görev açıldı" bildirimi sessizce kaybolurdu.
            OwnerUserId = _actor.UserId,
        };

        await _tasks.AddAsync(task, cancellationToken).ConfigureAwait(false);

        var initialStatus = request.Status ?? TaskRunStatus.Running;

        if (initialStatus != TaskRunStatus.Pending)
        {
            var initialTransition = task.ApplyStatus(initialStatus, now, "Görev oluşturuldu");
            await TrackTransitionAsync(initialTransition, cancellationToken).ConfigureAwait(false);
        }

        if (request.Notify)
        {
            await _notifications
                .EnqueueForTaskAsync(task, previousStatus: null, force: true, cancellationToken)
                .ConfigureAwait(false);
        }

        await _audit
            .RecordAsync("TaskRun.Create", nameof(TaskRun), task.Id, task.Title, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishEvent(task, "created");

        _logger.LogInformation(
            "Görev oluşturuldu {TaskRunId} '{Title}' durum {Status}.",
            task.Id,
            task.Title,
            task.Status);

        return task.ToDetail();
    }

    /// <inheritdoc />
    public async Task<TaskRunDetailResponse> UpdateAsync(
        Guid id,
        UpdateTaskRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        request = request with
        {
            Title = SecretRedactor.Redact(request.Title),
            Description = SecretRedactor.Redact(request.Description),
            Metadata = SecretRedactor.Redact(request.Metadata),
        };

        var task = await LoadAsync(id, cancellationToken).ConfigureAwait(false);

        task.Title = request.Title?.Trim() ?? task.Title;
        task.Description = request.Description ?? task.Description;
        task.Kind = request.Kind ?? task.Kind;
        task.Priority = request.Priority ?? task.Priority;
        task.Project = request.Project ?? task.Project;
        task.Branch = request.Branch ?? task.Branch;
        task.CommitSha = request.CommitSha ?? task.CommitSha;
        task.ChangedFileCount = request.ChangedFileCount ?? task.ChangedFileCount;
        task.TestsPassed = request.TestsPassed ?? task.TestsPassed;
        task.TestsTotal = request.TestsTotal ?? task.TestsTotal;
        task.InputTokens = request.InputTokens ?? task.InputTokens;
        task.OutputTokens = request.OutputTokens ?? task.OutputTokens;
        task.CacheCreationTokens = request.CacheCreationTokens ?? task.CacheCreationTokens;
        task.CacheReadTokens = request.CacheReadTokens ?? task.CacheReadTokens;

        // Model maliyetten önce yazılıyor: hesap hangi fiyat tablosunun geçerli olduğunu
        // bu alandan okuyor.
        task.AiModel = request.AiModel ?? task.AiModel;
        ApplyCost(task, request.CostUsd);
        task.TimeoutMinutes = request.TimeoutMinutes ?? task.TimeoutMinutes;
        task.LastHeartbeatAt = _clock.UtcNow;

        if (request.Metadata is { Count: > 0 })
        {
            var merged = new Dictionary<string, string>(JsonDictionary.Deserialize(task.MetadataJson));

            foreach (var pair in request.Metadata)
            {
                merged[pair.Key] = pair.Value;
            }

            task.MetadataJson = JsonDictionary.Serialize(merged);
        }

        _tasks.Update(task);

        await _audit
            .RecordAsync("TaskRun.Update", nameof(TaskRun), task.Id, null, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishEvent(task, "updated");

        return task.ToDetail();
    }

    /// <inheritdoc />
    public async Task<TaskRunDetailResponse> UpdateStatusAsync(
        Guid id,
        UpdateTaskStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        request = request with
        {
            Message = SecretRedactor.Redact(request.Message),
            ErrorMessage = SecretRedactor.Redact(request.ErrorMessage),
        };

        if (!EnumParser.TryParse<TaskRunStatus>(request.Status, out var next))
        {
            throw new BadRequestException(
                $"'{request.Status}' geçerli bir durum değil. Geçerli değerler: " +
                string.Join(", ", Enum.GetNames<TaskRunStatus>()));
        }

        var task = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var previous = task.Status;
        var now = ResolveMoment(request.OccurredAt, task.LastHeartbeatAt);

        var transition = task.ApplyStatus(next, now, request.Message);
        await TrackTransitionAsync(transition, cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(request.ErrorMessage))
        {
            task.ErrorMessage = request.ErrorMessage;
        }

        if (!string.IsNullOrWhiteSpace(request.Message))
        {
            var level = string.IsNullOrWhiteSpace(request.ErrorMessage)
                ? TaskLogLevel.Information
                : TaskLogLevel.Error;

            var log = task.AddLog(level, request.Message, now, "status");
            await _tasks.AddLogAsync(log, cancellationToken).ConfigureAwait(false);
        }

        _tasks.Update(task);

        if (transition is not null)
        {
            await EnqueueIfRequestedAsync(task, previous, request.Notify, cancellationToken).ConfigureAwait(false);
        }

        await _audit
            .RecordAsync("TaskRun.StatusChange", nameof(TaskRun), task.Id, $"{previous} -> {next}", cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishEvent(task, "updated");

        _logger.LogInformation("Görev {TaskRunId} durumu {From} -> {To}.", task.Id, previous, next);

        return task.ToDetail();
    }

    /// <inheritdoc />
    public async Task<TaskRunDetailResponse> CompleteAsync(
        Guid id,
        CompleteTaskRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        request = request with
        {
            Summary = SecretRedactor.Redact(request.Summary),
            ErrorMessage = SecretRedactor.Redact(request.ErrorMessage),
            Metadata = SecretRedactor.Redact(request.Metadata),
        };

        var task = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var previous = task.Status;
        var now = ResolveMoment(request.OccurredAt, task.LastHeartbeatAt);

        task.Summary = request.Summary ?? task.Summary;
        task.ErrorMessage = request.ErrorMessage ?? task.ErrorMessage;
        task.ErrorFile = request.ErrorFile ?? task.ErrorFile;
        task.ErrorLine = request.ErrorLine ?? task.ErrorLine;
        task.ChangedFileCount = request.ChangedFileCount ?? task.ChangedFileCount;
        task.TestsPassed = request.TestsPassed ?? task.TestsPassed;
        task.TestsTotal = request.TestsTotal ?? task.TestsTotal;
        task.InputTokens = request.InputTokens ?? task.InputTokens;
        task.OutputTokens = request.OutputTokens ?? task.OutputTokens;
        task.CacheCreationTokens = request.CacheCreationTokens ?? task.CacheCreationTokens;
        task.CacheReadTokens = request.CacheReadTokens ?? task.CacheReadTokens;

        // Model maliyetten önce yazılıyor: hesap hangi fiyat tablosunun geçerli olduğunu
        // bu alandan okuyor.
        task.AiModel = request.AiModel ?? task.AiModel;
        ApplyCost(task, request.CostUsd);
        task.InterruptedByUser = request.InterruptedByUser ?? task.InterruptedByUser;

        if (request.Metadata is { Count: > 0 })
        {
            var merged = new Dictionary<string, string>(JsonDictionary.Deserialize(task.MetadataJson));
            foreach (var pair in request.Metadata)
            {
                merged[pair.Key] = pair.Value;
            }
            task.MetadataJson = JsonDictionary.Serialize(merged);
        }

        var target = request.Success ? TaskRunStatus.Succeeded : TaskRunStatus.Failed;
        var note = request.Summary ?? request.ErrorMessage;
        var transition = task.ApplyStatus(target, now, note);
        await TrackTransitionAsync(transition, cancellationToken).ConfigureAwait(false);

        _tasks.Update(task);

        if (transition is not null)
        {
            await EnqueueIfRequestedAsync(task, previous, request.Notify ?? true, cancellationToken)
                .ConfigureAwait(false);
        }

        await _audit
            .RecordAsync("TaskRun.Complete", nameof(TaskRun), task.Id, target.ToString(), cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishEvent(task, "updated");

        _logger.LogInformation(
            "Görev {TaskRunId} tamamlandı: {Status}, süre {DurationMs} ms.",
            task.Id,
            task.Status,
            task.DurationMs);

        return task.ToDetail();
    }

    /// <inheritdoc />
    public async Task<TaskRunDetailResponse> CancelAsync(
        Guid id,
        CancelTaskRunRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        request = request with { Reason = SecretRedactor.Redact(request.Reason) };

        var task = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var previous = task.Status;
        var now = _clock.UtcNow;

        var transition = task.ApplyStatus(TaskRunStatus.Cancelled, now, request.Reason);
        await TrackTransitionAsync(transition, cancellationToken).ConfigureAwait(false);
        task.Summary = request.Reason ?? task.Summary;

        _tasks.Update(task);

        if (transition is not null)
        {
            await EnqueueIfRequestedAsync(task, previous, request.Notify, cancellationToken).ConfigureAwait(false);
        }

        await _audit
            .RecordAsync("TaskRun.Cancel", nameof(TaskRun), task.Id, request.Reason, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        PublishEvent(task, "updated");

        return task.ToDetail();
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var task = await LoadAsync(id, cancellationToken).ConfigureAwait(false);

        // Bildirim kayıtları görevle birlikte gider. Kritik olan bekleyenler: kayıt outbox'ta
        // kalırsa dağıtıcı onu yine gönderir ve telefona artık var olmayan bir görevin
        // bildirimi düşer. Gönderilmişler de silinir; panelde hayalet geçmiş kalmasın.
        var notifications = await _notificationRecords
            .ListByTaskAsync(task.Id, cancellationToken)
            .ConfigureAwait(false);

        var pendingCount = 0;
        var revokedCount = 0;

        foreach (var notification in notifications)
        {
            if (notification.Status is NotificationDeliveryStatus.Pending or NotificationDeliveryStatus.Sending)
            {
                pendingCount++;
            }
            else if (await TryRevokeAsync(notification, cancellationToken).ConfigureAwait(false))
            {
                revokedCount++;
            }

            _notificationRecords.Remove(notification);
        }

        // Log ve durum geçmişi FK üzerinden cascade ile gider.
        _tasks.Remove(task);

        await _audit
            .RecordAsync("TaskRun.Delete", nameof(TaskRun), task.Id, task.Title, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Silmede özet gönderilmiyor: istemcinin ihtiyacı olan tek şey, listeden düşürmesi
        // gereken kimlik.
        _events.Publish(new TaskEvent("deleted", task.Id, task.OwnerUserId, null, _clock.UtcNow));

        _logger.LogInformation(
            "Görev silindi: {TaskId} ({Title}). Silinen bildirim kaydı: {NotificationCount} " +
            "({PendingCount} tanesi gönderilmemişti, {RevokedCount} tanesi kanaldan geri çekildi).",
            task.Id,
            task.Title,
            notifications.Count,
            pendingCount,
            revokedCount);
    }

    /// <summary>
    /// Gönderilmiş bildirimi kanalından geri çeker; ntfy'de bu, abone telefondaki kopyayı
    /// da düşürür. En iyi çaba: kanal geri çekmeyi desteklemiyorsa, kimlik saklanmamışsa
    /// ya da istek başarısız olursa görev yine silinir.
    /// </summary>
    private async Task<bool> TryRevokeAsync(
        NotificationRecord notification,
        CancellationToken cancellationToken)
    {
        // Kimlik yalnızca başarılı gönderimlerde dolar; eski kayıtlarda hiç olmayabilir.
        if (string.IsNullOrWhiteSpace(notification.ProviderMessageId))
        {
            return false;
        }

        var provider = _providers.Resolve(notification.Channel);
        if (provider is null)
        {
            return false;
        }

        return await provider
            .RevokeAsync(
                notification.ProviderMessageId,
                notification.ChannelConfig?.SettingsJson ?? "{}",
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TaskLogResponse> AddLogAsync(
        Guid id,
        AddTaskLogRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        request = request with { Message = SecretRedactor.Redact(request.Message)! };

        var task = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var now = _clock.UtcNow;

        var log = task.AddLog(
            request.Level ?? TaskLogLevel.Information,
            request.Message,
            now,
            request.Source);

        await _tasks.AddLogAsync(log, cancellationToken).ConfigureAwait(false);
        _tasks.Update(task);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return log.ToResponse();
    }

    /// <inheritdoc />
    public async Task<TaskRunDetailResponse> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var task = await _tasks.GetWithHistoryAsync(id, cancellationToken).ConfigureAwait(false)
                   ?? throw new NotFoundException("Görev", id);

        return task.ToDetail();
    }

    /// <inheritdoc />
    public async Task<PagedResult<TaskRunSummaryResponse>> QueryAsync(
        TaskRunQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = await _tasks.QueryAsync(query.Normalized(), cancellationToken).ConfigureAwait(false);
        return page.Map(task => task.ToSummary());
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskLogResponse>> GetLogsAsync(
        Guid id,
        int limit = 500,
        CancellationToken cancellationToken = default)
    {
        var exists = await _tasks.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);

        if (exists is null)
        {
            throw new NotFoundException("Görev", id);
        }

        var logs = await _tasks
            .GetLogsAsync(id, limit <= 0 ? 500 : Math.Min(limit, 5000), cancellationToken)
            .ConfigureAwait(false);

        return [.. logs.Select(log => log.ToResponse())];
    }

    /// <summary>
    /// Geçiş kaydını kalıcılık katmanına açıkça bildirir. Kimlikler istemci tarafında
    /// üretildiği için yalnızca koleksiyona eklemek yeterli değildir.
    /// </summary>
    private async Task TrackTransitionAsync(TaskStatusHistory? transition, CancellationToken cancellationToken)
    {
        if (transition is not null)
        {
            await _tasks.AddStatusHistoryAsync(transition, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<TaskRun> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await _tasks.GetWithHistoryAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new NotFoundException("Görev", id);

    /// <summary>
    /// Bildirim kararı: <see langword="false"/> hiç gönderme, <see langword="true"/> kanal
    /// kurallarını yok sayarak gönder, <see langword="null"/> kanal kurallarına bırak.
    /// </summary>
    private async Task EnqueueIfRequestedAsync(
        TaskRun task,
        TaskRunStatus previous,
        bool? notify,
        CancellationToken cancellationToken)
    {
        if (notify == false)
        {
            return;
        }

        await _notifications
            .EnqueueForTaskAsync(task, previous, force: notify == true, cancellationToken)
            .ConfigureAwait(false);
    }
}
