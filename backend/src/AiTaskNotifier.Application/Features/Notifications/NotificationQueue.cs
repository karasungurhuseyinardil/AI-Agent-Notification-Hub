using AiTaskNotifier.Application.Abstractions.Dashboard;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Mapping;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Domain.Rules;
using Microsoft.Extensions.Logging;

namespace AiTaskNotifier.Application.Features.Notifications;

/// <summary>
/// Bildirimleri outbox tablosuna yazar. Kayıtlar çağıranın
/// <see cref="IUnitOfWork.SaveChangesAsync"/> çağrısıyla görev güncellemesiyle
/// aynı transaction'da kalıcı olur — böylece "görev güncellendi ama bildirim kayboldu"
/// durumu oluşamaz.
/// </summary>
public sealed class NotificationQueue : INotificationQueue
{
    private readonly INotificationChannelConfigRepository _channels;
    private readonly INotificationRepository _notifications;
    private readonly INotificationProviderResolver _providers;
    private readonly ITaskNotificationComposer _composer;
    private readonly ITokenUsageReader _tokenUsage;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<NotificationQueue> _logger;

    /// <summary>Yeni bir <see cref="NotificationQueue"/> oluşturur.</summary>
    /// <param name="channels">Kanal yapılandırma deposu.</param>
    /// <param name="notifications">Bildirim deposu.</param>
    /// <param name="providers">Sağlayıcı çözümleyici.</param>
    /// <param name="composer">Bildirim metni üretici.</param>
    /// <param name="tokenUsage">Token tüketimi okuyucusu.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public NotificationQueue(
        INotificationChannelConfigRepository channels,
        INotificationRepository notifications,
        INotificationProviderResolver providers,
        ITaskNotificationComposer composer,
        ITokenUsageReader tokenUsage,
        IDateTimeProvider clock,
        ILogger<NotificationQueue> logger)
    {
        _channels = channels;
        _notifications = notifications;
        _providers = providers;
        _composer = composer;
        _tokenUsage = tokenUsage;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationRecord>> EnqueueForTaskAsync(
        TaskRun task,
        TaskRunStatus? previousStatus,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(task);

        // Token özeti yalnızca görev bittiğinde okunur: ara durum bildirimleri (Running,
        // Waiting) sık gelir ve iki ek toplama sorgusunu hak etmez.
        var tokenUsage = TaskStatusRules.IsTerminal(task.Status)
            ? await _tokenUsage.GetSummaryAsync(task, cancellationToken).ConfigureAwait(false)
            : null;

        var draft = _composer.Compose(task, previousStatus, tokenUsage);

        // Kanallar görevin sahibinden okunur, isteği yapandan değil: bu yol arka plandaki
        // zaman aşımı gözcüsünden de geçiyor ve orada hiçbir kullanıcı bağlamı yok.
        var configs = await _channels
            .GetEnabledForOwnerAsync(task.OwnerUserId, cancellationToken)
            .ConfigureAwait(false);

        var created = new List<NotificationRecord>();

        foreach (var config in configs)
        {
            if (!ShouldSend(config, task.Status, draft.Priority, force))
            {
                continue;
            }

            created.Add(await CreateRecordAsync(config, draft, task.Id, task.OwnerUserId, cancellationToken)
                .ConfigureAwait(false));
        }

        if (created.Count == 0)
        {
            _logger.LogDebug(
                "Görev {TaskRunId} için {Status} durumunda eşleşen bildirim kanalı yok.",
                task.Id,
                task.Status);
        }

        return created;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationRecord>> EnqueueAsync(
        NotificationChannel? channel,
        NotificationDraft draft,
        Guid? taskRunId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var configs = await _channels.GetEnabledAsync(cancellationToken).ConfigureAwait(false);
        var created = new List<NotificationRecord>();

        foreach (var config in configs)
        {
            if (channel is not null && config.Channel != channel.Value)
            {
                continue;
            }

            if (_providers.Resolve(config.Channel) is null)
            {
                continue;
            }

            created.Add(await CreateRecordAsync(config, draft, taskRunId, config.OwnerUserId, cancellationToken)
                .ConfigureAwait(false));
        }

        return created;
    }

    private async Task<NotificationRecord> CreateRecordAsync(
        NotificationChannelConfig config,
        NotificationDraft draft,
        Guid? taskRunId,
        Guid? ownerUserId,
        CancellationToken cancellationToken)
    {
        var contextJson = draft.Context is { Count: > 0 } context
            ? JsonDictionary.Serialize(context)
            : null;

        // PostgreSQL sütun sınırı 2000 karakter: taşan bağlam gönderimi düşürmesin.
        if (contextJson is { Length: > 2000 })
        {
            contextJson = null;
        }

        var record = new NotificationRecord
        {
            // Sahip açıkça yazılır: kayıt arka planda da üretilebiliyor ve orada
            // SaveChanges'in damgalayacağı bir kullanıcı bağlamı yok.
            OwnerUserId = ownerUserId,
            TaskRunId = taskRunId,
            Channel = config.Channel,
            ChannelConfigId = config.Id,
            Title = draft.Title,
            Body = draft.Body,
            Priority = draft.Priority,
            Tags = draft.Tags.Count == 0 ? null : string.Join(',', draft.Tags),
            ClickUrl = draft.ClickUrl,
            ContextJson = contextJson,
            Status = NotificationDeliveryStatus.Pending,
            NextAttemptAt = _clock.UtcNow,
        };

        await _notifications.AddAsync(record, cancellationToken).ConfigureAwait(false);
        return record;
    }

    /// <summary>
    /// Kanal kuralı: öncelik eşiği her koşulda geçerlidir; <paramref name="force"/> yalnızca
    /// tetikleyici durum listesini atlar. Liste tanımlıysa ona bakılır, yoksa varsayılan olarak
    /// yalnızca terminal durumlar bildirim üretir.
    /// </summary>
    /// <remarks>
    /// Öncelik eşiğinin <c>force</c>'u da bağlaması bilinçli. Çağıran "bunu bildir" diyebilir
    /// ama kanalın sahibi "bu kadar önemsiz şeyi telefonuma gönderme" diyebilmeli: Claude Code
    /// hook'u her istemde <c>notify</c> ile bir "görev kuyruğa alındı" kaydı açıyor ve bu
    /// bildirim <see cref="NotificationPriority.Low"/>. Eşiği <c>Default</c> yapan kullanıcı
    /// başlangıç bildirimlerinden kurtulur, bekleyen ve biten görev bildirimleri düşmeye devam
    /// eder.
    /// </remarks>
    private bool ShouldSend(
        NotificationChannelConfig config,
        TaskRunStatus status,
        NotificationPriority priority,
        bool force)
    {
        if (_providers.Resolve(config.Channel) is null)
        {
            _logger.LogWarning(
                "{Channel} kanalı yapılandırılmış ama kayıtlı bir sağlayıcı yok; atlanıyor.",
                config.Channel);
            return false;
        }

        if (priority < config.MinimumPriority)
        {
            return false;
        }

        if (force)
        {
            return true;
        }

        var triggers = NotificationMappings.ParseTriggerStatuses(config.TriggerStatuses);

        return triggers.Count == 0
            ? TaskStatusRules.IsTerminal(status)
            : triggers.Contains(status);
    }
}
