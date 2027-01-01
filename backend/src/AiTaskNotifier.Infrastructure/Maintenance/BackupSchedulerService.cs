using AiTaskNotifier.Application.Abstractions.Maintenance;
using AiTaskNotifier.Application.Abstractions.Time;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Maintenance;

/// <summary>
/// Zamanlanmış yedekleme turu. Yedek almanın kendisi
/// <see cref="IDatabaseBackupService"/> içindedir; buradaki tek iş takvim.
/// </summary>
public sealed class BackupSchedulerService : BackgroundService
{
    private readonly IDatabaseBackupService _backups;
    private readonly IOptionsMonitor<BackupOptions> _options;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<BackupSchedulerService> _logger;

    /// <summary>Yeni bir <see cref="BackupSchedulerService"/> oluşturur.</summary>
    /// <param name="backups">Yedekleme servisi.</param>
    /// <param name="options">Yedekleme ayarları.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public BackupSchedulerService(
        IDatabaseBackupService backups,
        IOptionsMonitor<BackupOptions> options,
        IDateTimeProvider clock,
        ILogger<BackupSchedulerService> logger)
    {
        _backups = backups;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.CurrentValue.Enabled)
        {
            return;
        }

        if (!_backups.IsSupported)
        {
            // Yönetilen veritabanında yedek sağlayıcının işi. Sessizce beklemek yerine bir
            // kez söyleniyor: kurulumun yedeksiz olduğunu sanmak, yedeği olduğunu sanmaktan
            // iyidir.
            _logger.LogInformation(
                "Zamanlanmış yedekleme atlandı: bu sağlayıcının yedeği uygulama içinden alınamıyor.");
            return;
        }

        _logger.LogInformation(
            "Yedekleme başladı. Aralık: {IntervalHours} saat, saklanan: {RetainCount}, dizin: {Directory}.",
            _options.CurrentValue.IntervalHours,
            _options.CurrentValue.RetainCount,
            _backups.Directory);

        if (!_options.CurrentValue.RunOnStartup)
        {
            var lastBackupAt = _backups.List().Select(file => (DateTimeOffset?)file.CreatedAt).Max();

            if (!await DelayAsync(FirstDelay(lastBackupAt, _clock.UtcNow, Interval), stoppingToken).ConfigureAwait(false))
            {
                return;
            }
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _backups.CreateAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Yedek alınamaması uygulamayı durdurmaz; bir sonraki tur yeniden dener.
                _logger.LogError(exception, "Yedekleme başarısız oldu.");
            }

            if (!await DelayAsync(Interval, stoppingToken).ConfigureAwait(false))
            {
                break;
            }
        }

        _logger.LogInformation("Yedekleme durdu.");
    }

    private TimeSpan Interval => TimeSpan.FromHours(Math.Max(1, _options.CurrentValue.IntervalHours));

    /// <summary>
    /// Açılıştan ilk yedeğe kadar beklenecek süre. Aralık son yedekten sayılır, açılıştan
    /// değil: her gün kapanan bilgisayarda açılıştan sayılan 24 saat hiç dolmuyor ve yedek
    /// aylarca alınmıyordu.
    /// </summary>
    public static TimeSpan FirstDelay(DateTimeOffset? lastBackupAt, DateTimeOffset now, TimeSpan interval)
    {
        var settleTime = TimeSpan.FromMinutes(1);
        var remaining = lastBackupAt is null ? TimeSpan.Zero : lastBackupAt.Value + interval - now;

        // Saat geri alınmışsa son yedek gelecekte görünür; bir aralıktan fazla beklenmez.
        return remaining < settleTime ? settleTime : remaining > interval ? interval : remaining;
    }

    /// <summary>Verilen süre kadar bekler. Uygulama kapanıyorsa <see langword="false"/> döner.</summary>
    private static async Task<bool> DelayAsync(TimeSpan delay, CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
