using System.Security.Cryptography;
using System.Text;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Infrastructure.Notifications.Ntfy;
using AiTaskNotifier.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Persistence;

/// <summary>
/// Açılışta veritabanını hazırlar: migration'ları uygular, ilk API anahtarını ve
/// varsayılan bildirim kanalını oluşturur.
/// </summary>
public sealed class DatabaseInitializer
{
    private readonly AppDbContext _context;
    private readonly IApiKeyHasher _hasher;
    private readonly IPasswordHasher _passwords;
    private readonly IOptions<PersistenceOptions> _persistence;
    private readonly IOptions<SecurityOptions> _security;
    private readonly IOptions<NtfyBootstrapOptions> _ntfy;
    private readonly ILogger<DatabaseInitializer> _logger;

    /// <summary>İlk açılışta üretilen ve kullanıcıya bir kez gösterilen değerler.</summary>
    private string? _generatedApiKey;
    private string? _generatedTopicUrl;
    private string? _generatedUserEmail;
    private string? _generatedUserPassword;

    /// <summary>Yeni bir <see cref="DatabaseInitializer"/> oluşturur.</summary>
    /// <param name="context">Veritabanı bağlamı.</param>
    /// <param name="hasher">Anahtar üretici.</param>
    /// <param name="passwords">Parola türetici.</param>
    /// <param name="persistence">Veri erişim ayarları.</param>
    /// <param name="security">Güvenlik ayarları.</param>
    /// <param name="ntfy">ntfy bootstrap ayarları.</param>
    /// <param name="logger">Günlükçü.</param>
    public DatabaseInitializer(
        AppDbContext context,
        IApiKeyHasher hasher,
        IPasswordHasher passwords,
        IOptions<PersistenceOptions> persistence,
        IOptions<SecurityOptions> security,
        IOptions<NtfyBootstrapOptions> ntfy,
        ILogger<DatabaseInitializer> logger)
    {
        _context = context;
        _hasher = hasher;
        _passwords = passwords;
        _persistence = persistence;
        _security = security;
        _ntfy = ntfy;
        _logger = logger;
    }

    /// <summary>Veritabanını kullanılabilir duruma getirir.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>
    /// İlk çalıştırmada üretilen değerler. Kurulum adımı API anahtarını buradan alır:
    /// anahtar yalnızca hash'lenmiş hâlde saklandığı için sonradan hiçbir yerden okunamaz.
    /// </returns>
    public async Task<DatabaseInitializationResult> InitializeAsync(CancellationToken cancellationToken = default)
    {
        EnsureSqliteDirectoryExists();

        if (_persistence.Value.AutoMigrate)
        {
            await _context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }

        // Kullanıcı önce oluşturulur: ilk API anahtarı ve varsayılan bildirim kanalı ona
        // bağlanacak. Ters sırada oluşsalardı sahipsiz kalır, panelde oturum açan kimse
        // onları göremezdi.
        var ownerUserId = await SeedUserAsync(cancellationToken).ConfigureAwait(false);

        await SeedApiKeyAsync(ownerUserId, cancellationToken).ConfigureAwait(false);
        await SeedNtfyChannelAsync(ownerUserId, cancellationToken).ConfigureAwait(false);

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        WriteFirstRunFile();

        return new DatabaseInitializationResult(_generatedApiKey, _generatedTopicUrl);
    }

    /// <summary>
    /// İlk açılışta üretilen anahtarı ve ntfy konusunu exe'nin yanındaki bir dosyaya yazar.
    /// Taşınabilir kurulumda uygulama penceresiz de başlatılabiliyor; konsolu göremeyen
    /// kullanıcı bu değerleri başka hiçbir yerden okuyamaz (anahtar yalnızca hash'lenmiş
    /// hâlde saklanır, konu ise veritabanının içindedir).
    /// </summary>
    private void WriteFirstRunFile()
    {
        if (_generatedApiKey is null && _generatedTopicUrl is null && _generatedUserPassword is null)
        {
            return;
        }

        var path = Path.Combine(AppContext.BaseDirectory, "ILK-CALISTIRMA.txt");

        var lines = new List<string>
        {
            "AI Task Notifier — ilk çalıştırma bilgileri",
            $"Oluşturulma: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}",
            string.Empty,
        };

        if (_generatedUserPassword is not null)
        {
            lines.Add("PANEL GİRİŞİ:");
            lines.Add($"  E-posta : {_generatedUserEmail}");
            lines.Add($"  Parola  : {_generatedUserPassword}");
            lines.Add("  (İlk girişten sonra Ayarlar ekranından değiştirin.)");
            lines.Add(string.Empty);
        }

        if (_generatedApiKey is not null)
        {
            lines.Add("API ANAHTARI (atn CLI'ına ve Claude Code hook'larına bunu verin):");
            lines.Add($"  {_generatedApiKey}");
            lines.Add(string.Empty);
        }

        if (_generatedTopicUrl is not null)
        {
            lines.Add("NTFY KONUSU (telefonunuzdaki ntfy uygulamasında bu adrese abone olun):");
            lines.Add($"  {_generatedTopicUrl}");
            lines.Add(string.Empty);
        }

        lines.Add("Bu dosya bir paroladır. Okuduktan sonra silin veya güvenli bir yere taşıyın.");

        try
        {
            // BOM'lu UTF-8: dosya Not Defteri'nde ve eski araçlarda Türkçe karakterlerle açılsın.
            File.WriteAllLines(path, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            _logger.LogWarning("İlk çalıştırma bilgileri şu dosyaya yazıldı: {Path}", path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Salt okunur klasörden çalıştırılmış olabilir; konsoldaki satırlar zaten yazıldı.
            _logger.LogWarning(exception, "İlk çalıştırma dosyası yazılamadı: {Path}", path);
        }
    }

    /// <summary>
    /// SQLite eksik klasör oluşturmaz; veritabanı dosyasının klasörü yoksa migration
    /// "unable to open database file" ile patlar. Bu yüzden klasör önceden açılır.
    /// </summary>
    private void EnsureSqliteDirectoryExists()
    {
        if (!_context.Database.IsSqlite())
        {
            return;
        }

        var connectionString = _context.Database.GetConnectionString();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;

        if (string.IsNullOrWhiteSpace(dataSource) || dataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));

        if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
            _logger.LogInformation("Veritabanı klasörü oluşturuldu: {Directory}", directory);
        }
    }

    private async Task SeedApiKeyAsync(Guid? ownerUserId, CancellationToken cancellationToken)
    {
        if (await _context.ApiKeys.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var settings = _security.Value;
        var generated = string.IsNullOrWhiteSpace(settings.BootstrapApiKey);
        var rawKey = generated ? _hasher.GenerateKey() : settings.BootstrapApiKey!.Trim();

        _context.ApiKeys.Add(new ApiKey
        {
            OwnerUserId = ownerUserId,
            Name = settings.BootstrapApiKeyName,
            KeyHash = _hasher.Hash(rawKey),
            Last4 = rawKey.Length >= 4 ? rawKey[^4..] : rawKey,
            Scopes = ApiKeyScope.Admin | ApiKeyScope.Agent,
        });

        if (generated)
        {
            // Ham anahtar veritabanına yalnızca hash'li girer; kullanıcının okuyabileceği
            // tek yer bu satır ve WriteFirstRunFile'ın yazdığı dosyadır.
            _generatedApiKey = rawKey;

            _logger.LogWarning(
                "İlk API anahtarı üretildi. ŞİMDİ KOPYALAYIN, bir daha gösterilmeyecek: {ApiKey}",
                rawKey);
        }
        else
        {
            _logger.LogInformation("Bootstrap API anahtarı yapılandırmadan seed edildi.");
        }
    }

    /// <summary>
    /// Panelin ilk kullanıcısını oluşturur. E-posta yapılandırılmamışsa hiçbir şey
    /// yapılmaz: taşınabilir/yerel kurulumda panel zaten yalnızca localhost'tan
    /// erişilebilir olduğu için giriş ekranı zorunlu değil. Sunucuya açılan kurulumda
    /// <c>Security__BootstrapUserEmail</c> verilir ve giriş ekranı devreye girer.
    /// </summary>
    /// <returns>
    /// Yeni kayıtların bağlanacağı kullanıcı; kullanıcısız kurulumda <see langword="null"/>.
    /// </returns>
    private async Task<Guid?> SeedUserAsync(CancellationToken cancellationToken)
    {
        var settings = _security.Value;

        if (string.IsNullOrWhiteSpace(settings.BootstrapUserEmail))
        {
            return null;
        }

        var email = User.Normalize(settings.BootstrapUserEmail);

        // Kullanıcı zaten varsa yeniden oluşturulmaz ama kimliği yine de döner: aynı
        // açılışta üretilecek bir anahtar ya da kanal ona bağlansın.
        var existing = await _context.Users
            .FirstOrDefaultAsync(user => user.Email == email, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return existing.Id;
        }

        if (await _context.Users.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var generated = string.IsNullOrWhiteSpace(settings.BootstrapUserPassword);
        var password = generated ? GeneratePassword() : settings.BootstrapUserPassword!;

        var user = new User
        {
            Email = email,
            PasswordHash = _passwords.Hash(password),
            DisplayName = settings.BootstrapUserDisplayName,

            // İlk kullanıcı yöneticidir; başka kullanıcıyı açabilecek tek hesap odur.
            Role = UserRole.Admin,
        };

        _context.Users.Add(user);

        _generatedUserEmail = email;

        if (generated)
        {
            _generatedUserPassword = password;

            _logger.LogWarning(
                "Panel kullanıcısı oluşturuldu ve parola üretildi. ŞİMDİ KOPYALAYIN: {Email} / {Password}",
                _generatedUserEmail,
                password);
        }
        else
        {
            _logger.LogInformation("Panel kullanıcısı yapılandırmadan oluşturuldu: {Email}", _generatedUserEmail);
        }

        return user.Id;
    }

    /// <summary>Okunabilir ama tahmin edilemez bir başlangıç parolası üretir.</summary>
    private static string GeneratePassword()
    {
        var bytes = RandomNumberGenerator.GetBytes(18);

        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private async Task SeedNtfyChannelAsync(Guid? ownerUserId, CancellationToken cancellationToken)
    {
        var settings = _ntfy.Value;

        if (!settings.Enabled)
        {
            return;
        }

        var exists = await _context.NotificationChannels
            .AnyAsync(config => config.Channel == NotificationChannel.Ntfy, cancellationToken)
            .ConfigureAwait(false);

        if (exists)
        {
            return;
        }

        var generated = string.IsNullOrWhiteSpace(settings.Topic);
        var topic = generated ? GenerateTopic() : settings.Topic!.Trim();

        var ntfySettings = new NtfySettings
        {
            Server = string.IsNullOrWhiteSpace(settings.Server) ? NtfySettings.DefaultServer : settings.Server.TrimEnd('/'),
            Topic = topic,
            Token = settings.Token,
        };

        _context.NotificationChannels.Add(new NotificationChannelConfig
        {
            OwnerUserId = ownerUserId,
            Channel = NotificationChannel.Ntfy,
            Name = "Telefon (ntfy)",
            IsEnabled = true,
            SettingsJson = ntfySettings.ToJson(),
            MinimumPriority = NotificationPriority.Min,
        });

        _generatedTopicUrl = $"{ntfySettings.Server}/{topic}";

        _logger.LogWarning(
            "Varsayılan ntfy kanalı oluşturuldu. Telefonunuzdaki ntfy uygulamasında bu konuya abone olun: {Server}/{Topic}{Hint}",
            ntfySettings.Server,
            topic,
            generated ? " (konu otomatik üretildi — gizli tutun)" : string.Empty);
    }

    /// <summary>Tahmin edilmesi zor bir konu adı üretir; konu adı aynı zamanda paroladır.</summary>
    private static string GenerateTopic()
    {
        var bytes = RandomNumberGenerator.GetBytes(9);

        var encoded = Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        return $"atn-{encoded}";
    }
}

/// <summary>
/// İlk çalıştırmada üretilen ve bir daha okunamayacak değerler.
/// </summary>
/// <param name="ApiKey">Üretilen ham API anahtarı; anahtar zaten varsa <see langword="null"/>.</param>
/// <param name="NtfyTopicUrl">Üretilen ntfy konusunun adresi; kanal zaten varsa <see langword="null"/>.</param>
public sealed record DatabaseInitializationResult(string? ApiKey, string? NtfyTopicUrl);
