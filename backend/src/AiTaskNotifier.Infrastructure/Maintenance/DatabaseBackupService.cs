using System.Globalization;
using AiTaskNotifier.Application.Abstractions.Maintenance;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Maintenance;

/// <summary>
/// SQLite veritabanının tutarlı anlık görüntüsünü alır.
/// <para>
/// Kopyalama <c>VACUUM INTO</c> ile yapılır: motor kaynağı okurken kilidi kendisi yönetir,
/// dolayısıyla uygulama çalışmaya devam ederken alınan yedek yarım bir işlem içermez.
/// Dosyayı düz kopyalamak bunu garanti etmezdi — WAL dosyasındaki henüz birleşmemiş
/// sayfalar kopyanın dışında kalır ve yedek bozuk açılırdı.
/// </para>
/// </summary>
public sealed class DatabaseBackupService : IDatabaseBackupService
{
    /// <summary>Yedek dosyalarının ön eki; dizindeki diğer dosyalar bunlarla karışmasın.</summary>
    private const string FilePrefix = "atn-";

    private const string FileExtension = ".db";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<BackupOptions> _options;
    private readonly IOptionsMonitor<PersistenceOptions> _persistence;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<DatabaseBackupService> _logger;

    // Yedek alma sırayla yapılır: zamanlanmış tur ile panelden gelen istek çakışırsa
    // ikisi de aynı saniyeye denk gelen dosya adını kullanmaya çalışırdı.
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Yeni bir <see cref="DatabaseBackupService"/> oluşturur.</summary>
    /// <param name="scopeFactory">Kapsam fabrikası.</param>
    /// <param name="options">Yedekleme ayarları.</param>
    /// <param name="persistence">Veri erişim ayarları; sağlayıcı buradan okunur.</param>
    /// <param name="clock">Zaman kaynağı.</param>
    /// <param name="logger">Günlükçü.</param>
    public DatabaseBackupService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<BackupOptions> options,
        IOptionsMonitor<PersistenceOptions> persistence,
        IDateTimeProvider clock,
        ILogger<DatabaseBackupService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _persistence = persistence;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsSupported =>
        _persistence.CurrentValue.Provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public string Directory => Path.GetFullPath(_options.CurrentValue.Directory);

    /// <inheritdoc />
    public async Task<BackupFile> CreateAsync(CancellationToken cancellationToken = default)
    {
        if (!IsSupported)
        {
            // Yönetilen PostgreSQL'in yedeği sağlayıcının anlık görüntüsüyle alınır; buradan
            // "yedek aldım" demek, olmayan bir güvenceyi varmış gibi göstermek olurdu.
            throw new BadRequestException(
                $"'{_persistence.CurrentValue.Provider}' sağlayıcısının yedeği uygulama içinden alınamaz. " +
                "PostgreSQL için sağlayıcının anlık görüntüsünü ya da pg_dump'ı kullanın.");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var directory = Directory;
            System.IO.Directory.CreateDirectory(directory);

            var name = FilePrefix
                       + _clock.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                       + FileExtension;

            var path = Path.Combine(directory, name);

            // VACUUM INTO var olan dosyanın üzerine yazmaz; aynı saniyede ikinci istek
            // gelirse çakışan adı kendimiz ayırıyoruz.
            var suffix = 1;

            while (File.Exists(path))
            {
                name = $"{FilePrefix}{_clock.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{suffix++}{FileExtension}";
                path = Path.Combine(directory, name);
            }

            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var connection = context.Database.GetDbConnection();
            var wasClosed = connection.State != System.Data.ConnectionState.Open;

            if (wasClosed)
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            }

            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = "VACUUM INTO $path";

                var parameter = command.CreateParameter();
                parameter.ParameterName = "$path";
                parameter.Value = path;
                command.Parameters.Add(parameter);

                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                if (wasClosed)
                {
                    await connection.CloseAsync().ConfigureAwait(false);
                }
            }

            var info = new FileInfo(path);
            var created = new BackupFile(name, info.Length, _clock.UtcNow);

            _logger.LogInformation(
                "Veritabanı yedeği alındı: {FileName} ({SizeBytes} bayt).",
                created.FileName,
                created.SizeBytes);

            Prune();

            return created;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<BackupFile> List()
    {
        var directory = new DirectoryInfo(Directory);

        if (!directory.Exists)
        {
            return [];
        }

        return
        [
            .. directory
                .EnumerateFiles($"{FilePrefix}*{FileExtension}")
                .OrderByDescending(file => file.Name, StringComparer.Ordinal)
                .Select(file => new BackupFile(
                    file.Name,
                    file.Length,
                    new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero)))
        ];
    }

    /// <inheritdoc />
    public Stream? OpenRead(string fileName)
    {
        // Ad listeden doğrulanır: dosya adı istemciden geliyor ve birleştirilen yol
        // "../" ile dizinin dışına çıkabilirdi. Eşleşme tam ad üzerinden yapılıyor,
        // dolayısıyla ayırıcı içeren hiçbir değer geçemez.
        if (List().All(file => !string.Equals(file.FileName, fileName, StringComparison.Ordinal)))
        {
            return null;
        }

        var path = Path.Combine(Directory, fileName);

        return File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)
            : null;
    }

    /// <summary>Saklama tavanını aşan en eski yedekleri siler.</summary>
    private void Prune()
    {
        var retain = _options.CurrentValue.RetainCount;

        if (retain <= 0)
        {
            return;
        }

        foreach (var file in List().Skip(retain))
        {
            try
            {
                File.Delete(Path.Combine(Directory, file.FileName));
                _logger.LogInformation("Eski yedek silindi: {FileName}.", file.FileName);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Silinemeyen eski dosya yeni yedeği geçersiz kılmaz; bir sonraki turda
                // yeniden denenir.
                _logger.LogWarning(exception, "Eski yedek silinemedi: {FileName}.", file.FileName);
            }
        }
    }
}
