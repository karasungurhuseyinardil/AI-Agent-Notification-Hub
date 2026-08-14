using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Maintenance;

/// <summary>
/// Saklama süresi dolmuş görev ve bildirim kayıtlarını siler.
/// <para>
/// Kurulum hiç temizlenmezse veritabanı yalnızca büyür; yönetilen barındırmanın ücretsiz
/// katmanında bu er ya da geç yazma hatasına dönüşür. Silme bitmiş görevlerle sınırlıdır:
/// çalışan bir görevi yaşına bakarak silmek, sürmekte olan işi panelden yok ederdi.
/// </para>
/// </summary>
public sealed class DataRetentionService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<DataRetentionOptions> _options;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<DataRetentionService> _logger;

    /// <summary>Yeni bir <see cref="DataRetentionService"/> oluşturur.</summary>
    /// <param name="scopeFactory">Kapsam fabrikası.</param>
    /// <param name="options">Saklama ayarları.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public DataRetentionService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<DataRetentionOptions> options,
        IDateTimeProvider clock,
        ILogger<DataRetentionService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.CurrentValue.Enabled)
        {
            _logger.LogInformation("Veri temizliği yapılandırma ile devre dışı.");
            return;
        }

        _logger.LogInformation(
            "Veri temizliği başladı. Görev: {TaskDays} gün, bildirim: {NotificationDays} gün.",
            _options.CurrentValue.TaskDays,
            _options.CurrentValue.NotificationDays);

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
                _logger.LogError(exception, "Veri temizliği başarısız oldu.");
            }

            var interval = TimeSpan.FromHours(Math.Max(1, _options.CurrentValue.IntervalHours));

            try
            {
                await Task.Delay(interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("Veri temizliği durdu.");
    }

    /// <summary>Tek temizlik turu. Testlerden doğrudan çağrılabilsin diye ayrı tutuldu.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Silinen görev ve bildirim sayısı.</returns>
    public async Task<RetentionSweepResult> SweepAsync(CancellationToken cancellationToken = default)
    {
        var settings = _options.CurrentValue;
        var now = _clock.UtcNow;
        var batchSize = Math.Max(1, settings.BatchSize);

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var tasks = 0;
        var notifications = 0;

        if (settings.TaskDays > 0)
        {
            var threshold = now.AddDays(-settings.TaskDays);

            // Yalnızca bitmiş görevler: CompletedAt terminal duruma geçişte damgalanıyor,
            // dolayısıyla çalışan ve bekleyen görevler bu koşula hiç girmiyor.
            // Günlükler ve durum geçmişi görevle birlikte cascade siliniyor; bildirim
            // kaydının TaskRunId alanı null'a düşüyor ve kayıt kendi süresini bekliyor.
            var expired = await context.TaskRuns
                .IgnoreQueryFilters()
                .Where(task => task.CompletedAt != null && task.CompletedAt < threshold)
                .OrderBy(task => task.CompletedAt)
                .Take(batchSize)
                .Select(task => task.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            if (expired.Count > 0)
            {
                // Silme kimliğe göre yapılıyor: sağlayıcıların bir kısmı DELETE üzerinde
                // LIMIT desteklemiyor, tavanı sorgu tarafında uygulamak taşınabilir değil.
                tasks = await context.TaskRuns
                    .IgnoreQueryFilters()
                    .Where(task => expired.Contains(task.Id))
                    .ExecuteDeleteAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        if (settings.NotificationDays > 0)
        {
            var threshold = now.AddDays(-settings.NotificationDays);

            // Yeniden denemesi planlanmış kayıt korunuyor; kuyruktaki bir bildirimi
            // yaşına bakarak silmek, hiç düşmeyen bir uyarı demek olurdu.
            var expired = await context.Notifications
                .IgnoreQueryFilters()
                .Where(record => record.CreatedAt < threshold && record.NextAttemptAt == null)
                .OrderBy(record => record.CreatedAt)
                .Take(batchSize)
                .Select(record => record.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            if (expired.Count > 0)
            {
                notifications = await context.Notifications
                    .IgnoreQueryFilters()
                    .Where(record => expired.Contains(record.Id))
                    .ExecuteDeleteAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        if (tasks > 0 || notifications > 0)
        {
            _logger.LogInformation(
                "Veri temizliği {Tasks} görev ve {Notifications} bildirim sildi.",
                tasks,
                notifications);
        }

        return new RetentionSweepResult(tasks, notifications);
    }
}

/// <summary>Tek temizlik turunun sonucu.</summary>
/// <param name="DeletedTasks">Silinen görev sayısı.</param>
/// <param name="DeletedNotifications">Silinen bildirim sayısı.</param>
public readonly record struct RetentionSweepResult(int DeletedTasks, int DeletedNotifications);
