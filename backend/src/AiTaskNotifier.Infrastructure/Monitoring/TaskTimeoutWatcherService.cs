using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Realtime;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Mapping;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Monitoring;

/// <summary>
/// Sinyal göndermeyi kesen görevleri <see cref="TaskRunStatus.TimedOut"/> yapar ve bildirir.
/// <para>
/// Bu servis olmadan çöken bir agent'ın görevi sonsuza dek "çalışıyor" görünür; kullanıcı da
/// hiçbir zaman bildirim almaz — yani sessizce kaybolan görev, yanlış bildirimden daha kötüdür.
/// </para>
/// </summary>
public sealed class TaskTimeoutWatcherService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<TaskMonitoringOptions> _options;
    private readonly IDateTimeProvider _clock;
    private readonly ITaskEventStream _events;
    private readonly ILogger<TaskTimeoutWatcherService> _logger;

    /// <summary>Yeni bir <see cref="TaskTimeoutWatcherService"/> oluşturur.</summary>
    /// <param name="scopeFactory">Kapsam fabrikası.</param>
    /// <param name="options">Gözcü ayarları.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="events">Panele canlı olay yayını.</param>
    /// <param name="logger">Günlükçü.</param>
    public TaskTimeoutWatcherService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<TaskMonitoringOptions> options,
        IDateTimeProvider clock,
        ITaskEventStream events,
        ILogger<TaskTimeoutWatcherService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _clock = clock;
        _events = events;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.CurrentValue.Enabled)
        {
            _logger.LogInformation("Zaman aşımı gözcüsü yapılandırma ile devre dışı.");
            return;
        }

        _logger.LogInformation(
            "Zaman aşımı gözcüsü başladı. Varsayılan tolerans: {Minutes} dakika.",
            _options.CurrentValue.DefaultTimeoutMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Zaman aşımı taraması başarısız oldu.");
            }

            var interval = TimeSpan.FromSeconds(Math.Max(5, _options.CurrentValue.CheckIntervalSeconds));

            try
            {
                await Task.Delay(interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("Zaman aşımı gözcüsü durdu.");
    }

    /// <summary>Tek tarama turu. Testlerden doğrudan çağrılabilsin diye ayrı tutuldu.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Zaman aşımına uğratılan görev sayısı.</returns>
    public async Task<int> SweepAsync(CancellationToken cancellationToken = default)
    {
        var settings = _options.CurrentValue;

        using var scope = _scopeFactory.CreateScope();
        var tasks = scope.ServiceProvider.GetRequiredService<ITaskRunRepository>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationQueue>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var unfinished = await tasks.GetUnfinishedAsync(cancellationToken).ConfigureAwait(false);

        if (unfinished.Count == 0)
        {
            return 0;
        }

        var now = _clock.UtcNow;
        var timedOut = 0;

        foreach (var task in unfinished)
        {
            var tolerance = ResolveTolerance(task, settings);
            var silence = now - task.LastHeartbeatAt;
            var isAbandoned = settings.AbandonAfterDays > 0 && silence > TimeSpan.FromDays(settings.AbandonAfterDays);

            if (!isAbandoned && (tolerance is null || silence < tolerance.Value))
            {
                continue;
            }

            var previous = task.Status;
            var silenceText = DurationFormatter.Humanize((long)silence.TotalMilliseconds);

            // Terk edilmiş görev son sinyalinde bitmiş sayılır; bugünün tarihiyle kapansaydı
            // süresi aylar görünür ve ortalamayı bozardı.
            var transition = isAbandoned
                ? task.ApplyStatus(
                    TaskRunStatus.Cancelled,
                    task.LastHeartbeatAt,
                    $"{silenceText} boyunca sinyal alınamadı, takip kapatıldı.")
                : task.ApplyStatus(TaskRunStatus.TimedOut, now, $"{silenceText} boyunca sinyal alınamadı.");

            if (transition is null)
            {
                continue;
            }

            await tasks.AddStatusHistoryAsync(transition, cancellationToken).ConfigureAwait(false);

            if (!isAbandoned)
            {
                task.ErrorMessage ??= $"Görev {silenceText} boyunca sinyal göndermedi.";

                await notifications
                    .EnqueueForTaskAsync(task, previous, force: false, cancellationToken)
                    .ConfigureAwait(false);
            }

            try
            {
                // Her görev ayrı kaydedilir: arada silinen bir görev tüm taramayı düşürmesin.
                await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogDebug("Zaman aşımı kaydı sırasında görev silinmiş ya da değişmiş: {TaskRunId}.", task.Id);
                continue;
            }

            _events.Publish(new TaskEvent("updated", task.Id, task.OwnerUserId, task.ToSummary(), now));

            _logger.LogWarning(
                "Görev {TaskRunId} '{Title}' sinyal gelmediği için kapatıldı: {Status} ({Silence} sessizlik).",
                task.Id,
                task.Title,
                task.Status,
                silence);

            timedOut++;
        }

        return timedOut;
    }

    /// <summary>
    /// Görevin sessizlik toleransını çözer. Görev kendi değerini bildirmişse o kazanır;
    /// <c>0</c> zaman aşımını kapatır ve <see langword="null"/> döner.
    /// </summary>
    private static TimeSpan? ResolveTolerance(TaskRun task, TaskMonitoringOptions settings)
    {
        // Kullanıcıyı bekleyen görev sessizdir ama takılmış değildir.
        if (!TaskStatusRules.IsActive(task.Status))
        {
            return null;
        }

        var minutes = task.TimeoutMinutes ?? settings.DefaultTimeoutMinutes;
        return minutes <= 0 ? null : TimeSpan.FromMinutes(minutes);
    }
}
