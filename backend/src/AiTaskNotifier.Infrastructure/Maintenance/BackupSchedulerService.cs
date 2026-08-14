using AiTaskNotifier.Application.Abstractions.Maintenance;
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
    private readonly ILogger<BackupSchedulerService> _logger;

    /// <summary>Yeni bir <see cref="BackupSchedulerService"/> oluşturur.</summary>
    /// <param name="backups">Yedekleme servisi.</param>
    /// <param name="options">Yedekleme ayarları.</param>
    /// <param name="logger">Günlükçü.</param>
    public BackupSchedulerService(
        IDatabaseBackupService backups,
        IOptionsMonitor<BackupOptions> options,
        ILogger<BackupSchedulerService> logger)
    {
        _backups = backups;
        _options = options;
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
            if (!await DelayAsync(stoppingToken).ConfigureAwait(false))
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

            if (!await DelayAsync(stoppingToken).ConfigureAwait(false))
            {
                break;
            }
        }

        _logger.LogInformation("Yedekleme durdu.");
    }

    /// <summary>Bir sonraki tura kadar bekler. Uygulama kapanıyorsa <see langword="false"/> döner.</summary>
    private async Task<bool> DelayAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromHours(Math.Max(1, _options.CurrentValue.IntervalHours));

        try
        {
            await Task.Delay(interval, stoppingToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
