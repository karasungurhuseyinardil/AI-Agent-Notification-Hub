using System.Diagnostics;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Mapping;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Features.Notifications;

/// <summary>
/// Bildirim kullanım senaryolarının uygulaması.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private readonly INotificationRepository _notifications;
    private readonly INotificationChannelConfigRepository _channels;
    private readonly ITaskRunRepository _tasks;
    private readonly INotificationQueue _queue;
    private readonly INotificationProviderResolver _providers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditRecorder _audit;

    /// <summary>Yeni bir <see cref="NotificationService"/> oluşturur.</summary>
    /// <param name="notifications">Bildirim deposu.</param>
    /// <param name="channels">Kanal yapılandırma deposu.</param>
    /// <param name="tasks">Görev deposu; ilişkilendirilen görevin sahipliğini doğrulamak için.</param>
    /// <param name="queue">Bildirim kuyruğu.</param>
    /// <param name="providers">Sağlayıcı çözümleyici.</param>
    /// <param name="unitOfWork">İş birimi.</param>
    /// <param name="audit">Denetim kaydedici.</param>
    public NotificationService(
        INotificationRepository notifications,
        INotificationChannelConfigRepository channels,
        ITaskRunRepository tasks,
        INotificationQueue queue,
        INotificationProviderResolver providers,
        IUnitOfWork unitOfWork,
        IAuditRecorder audit)
    {
        _notifications = notifications;
        _channels = channels;
        _tasks = tasks;
        _queue = queue;
        _providers = providers;
        _unitOfWork = unitOfWork;
        _audit = audit;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationResponse>> SendAsync(
        SendNotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TaskRunId is { } taskRunId)
        {
            var task = await _tasks.GetByIdAsync(taskRunId, cancellationToken).ConfigureAwait(false);

            if (task is null)
            {
                throw new NotFoundException("Görev", taskRunId);
            }
        }

        var draft = new NotificationDraft(
            request.Title,
            request.Body,
            request.Priority ?? NotificationPriority.Default,
            request.Tags ?? [],
            request.ClickUrl);

        var records = await _queue
            .EnqueueAsync(request.Channel, draft, request.TaskRunId, cancellationToken)
            .ConfigureAwait(false);

        if (records.Count == 0)
        {
            throw new BadRequestException(
                "Eşleşen etkin bir bildirim kanalı yok. Önce /api/notifications/channels ile kanal tanımlayın.");
        }

        await _audit
            .RecordAsync("Notification.Send", nameof(NotificationRecord), null, request.Title, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return [.. records.Select(record => record.ToResponse())];
    }

    /// <inheritdoc />
    public async Task<PagedResult<NotificationResponse>> QueryAsync(
        NotificationQueryParameters query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var page = await _notifications.QueryAsync(query.Normalized(), cancellationToken).ConfigureAwait(false);
        return page.Map(record => record.ToResponse());
    }

    /// <inheritdoc />
    public async Task<TestProviderResponse> TestAsync(
        TestProviderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var provider = _providers.Resolve(request.Channel)
                       ?? throw new BadRequestException($"{request.Channel} kanalı için kayıtlı sağlayıcı yok.");

        var configs = await _channels.GetByChannelAsync(request.Channel, cancellationToken).ConfigureAwait(false);

        // Yalnızca etkin yapılandırma kabul edilir. Önceden pasif olana geri düşülüyordu
        // ve test gönderimi kuyruğu atlayıp doğrudan sağlayıcıyı çağırdığı için
        // dağıtıcının "kanal devre dışı" kontrolü de devreye girmiyordu: kullanıcı kanalı
        // pasife alıyor, test düğmesi yine telefonu titretiyordu.
        var config = configs.FirstOrDefault(item => item.IsEnabled);

        if (config is null)
        {
            throw new BadRequestException(
                configs.Count == 0
                    ? $"{request.Channel} kanalı için yapılandırma bulunamadı."
                    : $"{request.Channel} kanalı pasif. Test göndermek için önce etkinleştirin.");
        }

        var message = new NotificationMessage(
            Guid.NewGuid(),
            request.Channel,
            "🔔 AI Task Notifier",
            request.Message ?? "Test bildirimi. Bunu görüyorsan kanal çalışıyor.",
            NotificationPriority.Default,
            ["bell"],
            null,
            config.SettingsJson);

        var stopwatch = Stopwatch.StartNew();
        var result = await provider.SendAsync(message, cancellationToken).ConfigureAwait(false);
        stopwatch.Stop();

        return new TestProviderResponse(
            request.Channel,
            result.IsSuccess,
            result.Error,
            stopwatch.ElapsedMilliseconds);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NotificationChannelResponse>> GetChannelsAsync(
        CancellationToken cancellationToken = default)
    {
        var configs = await _channels.ListAsync(cancellationToken).ConfigureAwait(false);

        return
        [
            .. configs
                .OrderBy(config => config.Channel)
                .ThenBy(config => config.Name)
                .Select(config => config.ToResponse(_providers.Resolve(config.Channel) is not null))
        ];
    }

    /// <inheritdoc />
    public async Task<NotificationChannelResponse> CreateChannelAsync(
        SaveNotificationChannelRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var config = new NotificationChannelConfig
        {
            Channel = request.Channel,
            Name = request.Name.Trim(),
            IsEnabled = request.IsEnabled,
            SettingsJson = JsonDictionary.Serialize(request.Settings) ?? "{}",
            TriggerStatuses = FormatTriggers(request.TriggerStatuses),
            MinimumPriority = request.MinimumPriority ?? NotificationPriority.Min,
        };

        await _channels.AddAsync(config, cancellationToken).ConfigureAwait(false);

        await _audit
            .RecordAsync("Channel.Create", nameof(NotificationChannelConfig), config.Id, config.Name, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return config.ToResponse(_providers.Resolve(config.Channel) is not null);
    }

    /// <inheritdoc />
    public async Task<NotificationChannelResponse> UpdateChannelAsync(
        Guid id,
        SaveNotificationChannelRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var config = await _channels.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                     ?? throw new NotFoundException("Bildirim kanalı", id);

        config.Channel = request.Channel;
        config.Name = request.Name.Trim();
        config.IsEnabled = request.IsEnabled;
        config.MinimumPriority = request.MinimumPriority ?? config.MinimumPriority;

        // null -> dokunma; boş liste -> varsayılan (yalnızca terminal durumlar) kuralına dön.
        if (request.TriggerStatuses is not null)
        {
            config.TriggerStatuses = FormatTriggers(request.TriggerStatuses);
        }

        if (request.Settings is { Count: > 0 })
        {
            var merged = new Dictionary<string, string>(
                JsonDictionary.Deserialize(config.SettingsJson),
                StringComparer.OrdinalIgnoreCase);

            foreach (var pair in request.Settings)
            {
                // Gizli alanlar GET yanıtında "****1234" diye maskelenir; istemci aynı maskeyi
                // geri yollarsa mevcut sırrın üstüne yazma.
                if (IsSecretKey(pair.Key)
                    && merged.TryGetValue(pair.Key, out var existingSecret)
                    && IsMaskedValue(pair.Value, existingSecret))
                {
                    continue;
                }

                // İsteğe bağlı alanlar (ör. apiUrl, issueNumber) boş metinle temizlenebilir.
                if (string.IsNullOrWhiteSpace(pair.Value))
                {
                    merged.Remove(pair.Key);
                }
                else
                {
                    merged[pair.Key] = pair.Value;
                }
            }

            config.SettingsJson = JsonDictionary.Serialize(merged) ?? "{}";
        }

        _channels.Update(config);

        await _audit
            .RecordAsync("Channel.Update", nameof(NotificationChannelConfig), config.Id, config.Name, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return config.ToResponse(_providers.Resolve(config.Channel) is not null);
    }

    /// <inheritdoc />
    public async Task DeleteChannelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var config = await _channels.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                     ?? throw new NotFoundException("Bildirim kanalı", id);

        _channels.Remove(config);

        await _audit
            .RecordAsync("Channel.Delete", nameof(NotificationChannelConfig), id, config.Name, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var record = await _notifications.GetByIdAsync(id, cancellationToken).ConfigureAwait(false)
                     ?? throw new NotFoundException("Bildirim kaydı", id);

        _notifications.Remove(record);

        await _audit
            .RecordAsync("Notification.Delete", nameof(NotificationRecord), id, record.Title, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<int> ClearHistoryAsync(CancellationToken cancellationToken = default)
    {
        var all = await _notifications.ListAsync(cancellationToken).ConfigureAwait(false);

        // Kuyrukta bekleyen ya da o an gönderilen kayıtlara dokunma: silinirlerse
        // dispatcher yarı yolda kalır ve bildirim sessizce kaybolur.
        var removable = all
            .Where(record => record.Status is not (NotificationDeliveryStatus.Pending or NotificationDeliveryStatus.Sending))
            .ToList();

        foreach (var record in removable)
        {
            _notifications.Remove(record);
        }

        if (removable.Count == 0)
        {
            return 0;
        }

        await _audit
            .RecordAsync(
                "Notification.ClearHistory",
                nameof(NotificationRecord),
                null,
                $"{removable.Count} kayıt silindi",
                cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return removable.Count;
    }

    private static string? FormatTriggers(IReadOnlyList<TaskRunStatus>? statuses) =>
        statuses is null || statuses.Count == 0
            ? null
            : string.Join(',', statuses.Distinct());

    private static bool IsSecretKey(string key) =>
        key.Contains("token", StringComparison.OrdinalIgnoreCase)
        || key.Contains("secret", StringComparison.OrdinalIgnoreCase)
        || key.Contains("password", StringComparison.OrdinalIgnoreCase)
        || key.Contains("key", StringComparison.OrdinalIgnoreCase);

    private static bool IsMaskedValue(string incoming, string existing)
    {
        var trimmed = incoming.Trim();

        if (trimmed == "****")
        {
            return true;
        }

        return existing.Length > 4
               && trimmed.Equals($"****{existing[^4..]}", StringComparison.Ordinal);
    }
}
