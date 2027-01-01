using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Notifications;

/// <summary>
/// Outbox'taki bekleyen bildirimleri gönderir.
/// <para>
/// İstek yolundan ayrıldığı için ntfy'ın yavaşlığı API yanıt süresini etkilemez;
/// uygulama yeniden başlasa bile kayıtlar veritabanında durduğu için bildirim kaybolmaz.
/// </para>
/// </summary>
public sealed class NotificationDispatcherService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly INotificationProviderResolver _providers;
    private readonly IOptionsMonitor<NotificationDispatcherOptions> _options;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<NotificationDispatcherService> _logger;

    /// <summary>Yeni bir <see cref="NotificationDispatcherService"/> oluşturur.</summary>
    /// <param name="scopeFactory">Kapsam fabrikası.</param>
    /// <param name="providers">Sağlayıcı çözümleyici.</param>
    /// <param name="options">Dağıtıcı ayarları.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public NotificationDispatcherService(
        IServiceScopeFactory scopeFactory,
        INotificationProviderResolver providers,
        IOptionsMonitor<NotificationDispatcherOptions> options,
        IDateTimeProvider clock,
        ILogger<NotificationDispatcherService> logger)
    {
        _scopeFactory = scopeFactory;
        _providers = providers;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.CurrentValue.Enabled)
        {
            _logger.LogWarning("Bildirim dağıtıcısı yapılandırma ile devre dışı bırakıldı.");
            return;
        }

        _logger.LogInformation(
            "Bildirim dağıtıcısı başladı. Kanallar: {Channels}.",
            string.Join(", ", _providers.SupportedChannels));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processed = await ProcessBatchAsync(stoppingToken).ConfigureAwait(false);

                if (processed == 0)
                {
                    var delay = TimeSpan.FromSeconds(Math.Max(1, _options.CurrentValue.PollIntervalSeconds));
                    await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Döngü hiçbir koşulda ölmemeli; aksi hâlde bildirimler sessizce durur.
                _logger.LogError(exception, "Bildirim dağıtım turu başarısız oldu.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false);
            }
        }

        _logger.LogInformation("Bildirim dağıtıcısı durdu.");
    }

    private async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var settings = _options.CurrentValue;

        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var due = await repository
            .GetDueAsync(_clock.UtcNow, Math.Max(1, settings.BatchSize), cancellationToken)
            .ConfigureAwait(false);

        if (due.Count == 0)
        {
            return 0;
        }

        var processed = 0;

        foreach (var record in due)
        {
            // Her kayıt bağımsız gönderilip kaydedilir: toplu kayıtta uygulama kapanışı ya da
            // arada silinen bir kayıt tüm partiyi geri alır ve önceden gitmiş bildirimler
            // yinelenerek tekrar gönderilirdi.
            await DeliverAsync(record, settings, cancellationToken).ConfigureAwait(false);

            try
            {
                await unitOfWork.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                processed++;
            }
            catch (DbUpdateConcurrencyException)
            {
                // Kayıt gönderim sırasında kullanıcı tarafından silinmiş; kalan kayıtlar etkilenmesin.
                _logger.LogDebug("Bildirim kaydı gönderim sırasında silinmiş: {NotificationId}.", record.Id);
            }
        }

        return processed;
    }

    private async Task DeliverAsync(
        NotificationRecord record,
        NotificationDispatcherOptions settings,
        CancellationToken cancellationToken)
    {
        var provider = _providers.Resolve(record.Channel);

        if (provider is null)
        {
            record.Status = NotificationDeliveryStatus.Cancelled;
            record.LastError = $"{record.Channel} kanalı için kayıtlı sağlayıcı yok.";
            return;
        }

        if (record.ChannelConfig is { IsEnabled: false })
        {
            record.Status = NotificationDeliveryStatus.Cancelled;
            record.LastError = "Kanal devre dışı bırakıldı.";
            return;
        }

        var message = new NotificationMessage(
            record.Id,
            record.Channel,
            record.Title,
            record.Body,
            record.Priority,
            SplitTags(record.Tags),
            record.ClickUrl,
            record.ChannelConfig?.SettingsJson ?? "{}",
            JsonDictionary.Deserialize(record.ContextJson),
            record.TaskRunId);

        record.AttemptCount++;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, settings.SendTimeoutSeconds)));

        NotificationResult result;

        try
        {
            result = await provider.SendAsync(message, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor: kaydı bekleyen bırak, sonraki açılışta tekrar denensin.
            record.AttemptCount--;
            throw;
        }
        catch (OperationCanceledException)
        {
            result = NotificationResult.Transient("Gönderim zaman aşımına uğradı.");
        }
        catch (Exception exception)
        {
            result = NotificationResult.Transient(exception.Message);
        }

        if (result.IsSuccess)
        {
            record.Status = NotificationDeliveryStatus.Sent;
            record.SentAt = _clock.UtcNow;
            record.NextAttemptAt = null;
            record.LastError = null;
            record.ProviderMessageId = Truncate(result.ProviderMessageId, 200);
            return;
        }

        record.LastError = Truncate(result.Error, 2000);

        if (result.IsTargetGone && record.ChannelConfig is { } goneChannel)
        {
            goneChannel.IsEnabled = false;
            _logger.LogInformation("Hedefi artık olmayan kanal kapatıldı: {ChannelId}.", goneChannel.Id);
        }

        var attemptsExhausted = record.AttemptCount >= Math.Max(1, settings.MaxAttempts);

        if (!result.IsRetryable || attemptsExhausted)
        {
            record.Status = NotificationDeliveryStatus.Failed;
            record.NextAttemptAt = null;

            _logger.LogError(
                "Bildirim {NotificationId} ({Channel}) kalıcı olarak başarısız: {Error}",
                record.Id,
                record.Channel,
                result.Error);

            return;
        }

        record.NextAttemptAt = _clock.UtcNow.Add(Backoff(record.AttemptCount, settings));

        _logger.LogWarning(
            "Bildirim {NotificationId} ({Channel}) {Attempt}. denemede başarısız, {NextAttempt} zamanında tekrar denenecek: {Error}",
            record.Id,
            record.Channel,
            record.AttemptCount,
            record.NextAttemptAt,
            result.Error);
    }

    /// <summary>Üstel geri çekilme: 5s, 10s, 20s, 40s… üst sınıra kadar.</summary>
    private static TimeSpan Backoff(int attempt, NotificationDispatcherOptions settings)
    {
        var seconds = Math.Max(1, settings.BackoffBaseSeconds) * Math.Pow(2, Math.Max(0, attempt - 1));
        return TimeSpan.FromSeconds(Math.Min(seconds, Math.Max(1, settings.BackoffMaxSeconds)));
    }

    private static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : value[..maxLength];

    private static IReadOnlyList<string> SplitTags(string? tags) =>
        string.IsNullOrWhiteSpace(tags)
            ? []
            : [.. tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
}
