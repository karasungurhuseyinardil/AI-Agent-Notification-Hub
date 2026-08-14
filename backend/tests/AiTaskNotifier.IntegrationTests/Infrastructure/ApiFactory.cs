using AiTaskNotifier.Application.Abstractions.Email;
using AiTaskNotifier.Application.Abstractions.Notifications;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AiTaskNotifier.IntegrationTests.Infrastructure;

/// <summary>
/// Testler için uygulamayı ayağa kaldırır.
/// <para>
/// Gerçek SQLite dosyası kullanılır (bellek içi sağlayıcı değil): amaç, üretimde
/// çalışacak sorguların gerçekten çevrilebildiğini doğrulamak. Bellek içi sağlayıcı
/// bu sınıftan hataları gizlerdi.
/// </para>
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Testlerin kullandığı yönetici anahtarı.</summary>
    public const string AdminApiKey = "atn_integration_admin_key";

    /// <summary>Zaman aşımı gözcüsünün testlerdeki varsayılan toleransı (dakika).</summary>
    public const int DefaultTimeoutMinutes = 30;

    /// <summary>Testlerin kullandığı panel kullanıcısı.</summary>
    public const string UserEmail = "test@atn.local";

    /// <summary>Testlerin kullandığı panel parolası.</summary>
    public const string UserPassword = "integration-test-password";

    /// <summary>Bildirim bağlantılarının kurulduğu panel adresi.</summary>
    public const string PanelBaseUrl = "https://atn.test";

    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"atn-test-{Guid.NewGuid():N}.db");

    /// <summary>Bu örneğin yedeklerini yazdığı geçici dizin.</summary>
    public string BackupDirectory { get; } =
        Path.Combine(Path.GetTempPath(), $"atn-test-backup-{Guid.NewGuid():N}");

    /// <summary>Ağ yerine belleğe yazan sahte bildirim sağlayıcısı.</summary>
    public RecordingNotificationProvider Notifications { get; } = new();

    /// <summary>E-posta yerine belleğe yazan sahte sıfırlama göndericisi.</summary>
    public RecordingPasswordResetNotifier PasswordResets { get; } = new();

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:ConnectionString"] = $"Data Source={_databasePath}",
                ["Security:BootstrapApiKey"] = AdminApiKey,
                ["Security:RateLimitPerMinute"] = "10000",
                ["Security:BootstrapUserEmail"] = UserEmail,
                ["Security:BootstrapUserPassword"] = UserPassword,

                // TestServer düz HTTP konuşur; güvenli çerez açık kalsaydı istemci
                // çerezi hiç saklamaz ve oturum testleri anlamsızlaşırdı.
                ["Security:UseSecureCookies"] = "false",

                // Arka plan servisleri testlerde kapalı: her test kendi turunu açıkça tetikler,
                // böylece zamanlamaya bağlı kırılgan testler oluşmaz.
                ["Notifications:Dispatcher:Enabled"] = "false",
                ["Tasks:Monitoring:Enabled"] = "false",
                ["Tasks:Monitoring:DefaultTimeoutMinutes"] = DefaultTimeoutMinutes.ToString(),
                ["Retention:Enabled"] = "false",

                // Zamanlanmış yedek kapalı; testler yedeği uç noktadan tetikler. Dizin her
                // örnekte ayrı: paralel çalışan sınıflar birbirinin dosyasını saymasın.
                ["Backup:Enabled"] = "false",
                ["Backup:Directory"] = BackupDirectory,

                ["Notifications:Ntfy:Topic"] = "integration-test",

                // Bildirimlerdeki "görev ayrıntısına git" bağlantısının kurulduğu adres.
                ["Panel:BaseUrl"] = PanelBaseUrl,
                ["Serilog:MinimumLevel:Default"] = "Warning",

                // Sink adlandırılmış olduğu için yola nokta atışı müdahale edebiliyoruz.
                // Her örnek kendi dosyasına yazar; aksi hâlde paralel çalışan test sınıfları
                // aynı günlük dosyasını kilitler.
                ["Serilog:WriteTo:file:Args:path"] =
                    Path.Combine(Path.GetTempPath(), $"atn-test-log-{Guid.NewGuid():N}-.log"),
            }));

        // En son kaydedilen sağlayıcı kazanır; gerçek ntfy sağlayıcısını böyle geçersiz kılıyoruz.
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<INotificationProvider>(Notifications);

            // SMTP yapılandırılmadığı için gerçek gönderici kapalı rapor ederdi ve
            // sıfırlama akışı hiç açılmazdı; testlerde yerine bunu koyuyoruz.
            services.RemoveAll<IPasswordResetNotifier>();
            services.AddSingleton<IPasswordResetNotifier>(PasswordResets);
        });
    }

    /// <summary>Yönetici anahtarı ekli bir istemci üretir.</summary>
    public HttpClient CreateAuthenticatedClient(string? apiKey = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", apiKey ?? AdminApiKey);
        return client;
    }

    /// <summary>
    /// Çerezleri saklayan bir istemci üretir. API anahtarı başlığı eklenmez; oturum
    /// akışını sınamak için gereken tam da budur.
    /// </summary>
    public HttpClient CreateCookieClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

    /// <summary>Verilen kimlikle giriş yapmış, çerezini taşıyan bir istemci üretir.</summary>
    /// <param name="email">Giriş kimliği; verilmezse bootstrap yöneticisi.</param>
    /// <param name="password">Parola; verilmezse bootstrap parolası.</param>
    /// <exception cref="InvalidOperationException">Giriş başarısızsa.</exception>
    public async Task<HttpClient> CreateSignedInClientAsync(string? email = null, string? password = null)
    {
        var client = CreateCookieClient();

        var response = await client.PostJsonAsync("/api/auth/login", new
        {
            email = email ?? UserEmail,
            password = password ?? UserPassword,
        });

        if (!response.IsSuccessStatusCode)
        {
            client.Dispose();
            throw new InvalidOperationException($"Giriş başarısız: {response.StatusCode} ({email ?? UserEmail}).");
        }

        return client;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
        {
            return;
        }

        foreach (var path in new[] { _databasePath, $"{_databasePath}-shm", $"{_databasePath}-wal" })
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
                // Dosya hâlâ kilitliyse bırak; geçici klasör zaten temizlenir.
            }
        }

        try
        {
            if (System.IO.Directory.Exists(BackupDirectory))
            {
                System.IO.Directory.Delete(BackupDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Aynı gerekçe: temizlik en iyi çaba.
        }
    }
}
