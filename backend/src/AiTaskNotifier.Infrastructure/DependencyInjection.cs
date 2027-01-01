using AiTaskNotifier.Application.Abstractions.Email;
using AiTaskNotifier.Application.Abstractions.Maintenance;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Pricing;
using AiTaskNotifier.Application.Abstractions.Realtime;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Infrastructure.Email;
using AiTaskNotifier.Infrastructure.Maintenance;
using AiTaskNotifier.Infrastructure.Monitoring;
using AiTaskNotifier.Infrastructure.Pricing;
using AiTaskNotifier.Infrastructure.Notifications;
using AiTaskNotifier.Infrastructure.Realtime;
using AiTaskNotifier.Infrastructure.Notifications.Fcm;
using AiTaskNotifier.Infrastructure.Notifications.Git;
using AiTaskNotifier.Infrastructure.Notifications.Ntfy;
using AiTaskNotifier.Infrastructure.Persistence;
using AiTaskNotifier.Infrastructure.Persistence.Repositories;
using AiTaskNotifier.Infrastructure.Security;
using AiTaskNotifier.Infrastructure.Time;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure;

/// <summary>
/// Infrastructure katmanının servis kayıtları.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Veri erişimi, bildirim sağlayıcıları, güvenlik ve arka plan servislerini kaydeder.
    /// </summary>
    /// <param name="services">Servis koleksiyonu.</param>
    /// <param name="configuration">Yapılandırma.</param>
    /// <returns>Zincirleme için aynı koleksiyon.</returns>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<PersistenceOptions>(configuration.GetSection(PersistenceOptions.SectionName));
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<NtfyBootstrapOptions>(configuration.GetSection(NtfyBootstrapOptions.SectionName));
        services.Configure<FcmOptions>(configuration.GetSection(FcmOptions.SectionName));
        services.Configure<NotificationDispatcherOptions>(
            configuration.GetSection(NotificationDispatcherOptions.SectionName));
        services.Configure<TaskMonitoringOptions>(configuration.GetSection(TaskMonitoringOptions.SectionName));
        services.Configure<DataRetentionOptions>(configuration.GetSection(DataRetentionOptions.SectionName));
        services.Configure<BackupOptions>(configuration.GetSection(BackupOptions.SectionName));
        services.Configure<PanelOptions>(configuration.GetSection(PanelOptions.SectionName));
        services.Configure<ModelPricingOptions>(configuration.GetSection(ModelPricingOptions.SectionName));

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<ITokenCostCalculator, TokenCostCalculator>();
        services.AddSingleton<IApiKeyHasher, ApiKeyHasher>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        AddPersistence(services, configuration);
        AddNotifications(services);

        // Oturum çerezini imzalayan anahtarlar veritabanında saklanır. Varsayılan yer
        // dosya sistemidir; yönetilen barındırmada o dizin her yeniden başlatmada silinir
        // ve herkes oturumundan düşer — ücretsiz katmanlarda kapsayıcı sık uyuduğu için
        // bu neredeyse her erişimde yaşanırdı.
        services.AddDataProtection()
            .SetApplicationName("AiTaskNotifier")
            .PersistKeysToDbContext<AppDbContext>();

        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));

        services.AddSingleton<IRegistrationGate, RegistrationGate>();
        AddEmail(services);
        services.AddSingleton<IPasswordResetNotifier, PasswordResetNotifier>();
        services.AddScoped<IAuditRecorder, AuditRecorder>();
        services.AddScoped<DatabaseInitializer>();
        services.AddSingleton<IDatabaseBackupService, DatabaseBackupService>();

        // Tekil: dinleyici listesi süreç boyunca yaşamalı, istek kapsamında değil.
        services.AddSingleton<ITaskEventStream, TaskEventStream>();
        services.AddHostedService<TaskTimeoutWatcherService>();
        services.AddHostedService<DataRetentionService>();
        services.AddHostedService<BackupSchedulerService>();

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>("database", HealthStatus.Unhealthy, ["ready"]);

        return services;
    }

    /// <summary>
    /// Veri erişimini kaydeder.
    /// <para>
    /// Seçenekler kayıt anında değil, DI'dan çözülürken okunur. Kayıt anında okumak,
    /// daha sonra eklenen yapılandırma kaynaklarını (ortam değişkenleri, test geçersiz
    /// kılmaları, yeniden yükleme) görünmez kılardı.
    /// </para>
    /// </summary>
    private static void AddPersistence(IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>((serviceProvider, builder) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<PersistenceOptions>>().Value;

            switch (options.Provider.ToUpperInvariant())
            {
                case "SQLITE":
                    builder.UseSqlite(
                        options.ConnectionString,
                        sqlite => sqlite.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName));
                    break;

                case "POSTGRES":
                case "POSTGRESQL":
                    builder.UseNpgsql(options.ConnectionString, npgsql =>
                    {
                        // Migration'lar ayrı bir derlemede: iki sağlayıcının migration'ları
                        // aynı derlemede duramaz, EF hangi model anlık görüntüsünü
                        // kullanacağını ayırt edemez.
                        npgsql.MigrationsAssembly(PersistenceOptions.PostgresMigrationsAssembly);

                        // Yönetilen barındırmada veritabanı ağın öbür ucunda; anlık kopan
                        // bağlantı uygulamayı devirmemeli.
                        npgsql.EnableRetryOnFailure(
                            maxRetryCount: 5,
                            maxRetryDelay: TimeSpan.FromSeconds(10),
                            errorCodesToAdd: null);
                    });
                    break;

                default:
                    throw new NotSupportedException(
                        $"'{options.Provider}' veritabanı sağlayıcısı desteklenmiyor. Desteklenen: Sqlite, Postgres.");
            }

            // TaskLog ve TaskStatusHistory zorunlu bir gezinme ile filtreli TaskRun'a
            // bağlı ama kendileri filtre taşımıyor; EF bunu olası bir yalıtım boşluğu
            // sayıp her açılışta uyarı basıyor. Burada boşluk yok: bu satırlara yalnızca
            // görev kimliği üzerinden erişiliyor ve o kimlik zaten filtreli bir sorgudan
            // geçiyor. Uyarı bilinçli olarak susturuluyor ki gerçek uyarılar kaybolmasın.
            builder.ConfigureWarnings(warnings => warnings.Ignore(
                CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));

            if (options.EnableDetailedErrors)
            {
                builder.EnableDetailedErrors();
                builder.EnableSensitiveDataLogging();
            }
        });

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ITaskRunRepository, TaskRunRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationChannelConfigRepository, NotificationChannelConfigRepository>();
        services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
    }

    /// <summary>
    /// E-posta göndericisini kaydeder.
    /// <para>
    /// Yol <c>Email:ApiKey</c> ile seçilir: doluysa HTTPS API, boşsa SMTP. Seçim çözüm
    /// anında bir kez yapılır; ayarlar ortam değişkeninden geliyor ve değişmeleri zaten
    /// yeniden başlatma gerektiriyor.
    /// </para>
    /// </summary>
    private static void AddEmail(IServiceCollection services)
    {
        services.AddHttpClient(BrevoEmailSender.HttpClientName, client =>
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AiTaskNotifier/1.0"));

        services.AddSingleton<SmtpEmailSender>();
        services.AddSingleton<BrevoEmailSender>();

        services.AddSingleton<IEmailSender>(provider =>
            provider.GetRequiredService<IOptions<EmailOptions>>().Value.UsesApi
                ? provider.GetRequiredService<BrevoEmailSender>()
                : provider.GetRequiredService<SmtpEmailSender>());
    }

    /// <summary>
    /// Bildirim sağlayıcılarını kaydeder.
    /// <para>
    /// Yeni kanal eklerken tek yapılacak iş buraya bir satır eklemektir; çözümleyici,
    /// kuyruk ve dağıtıcı değişmez.
    /// </para>
    /// </summary>
    private static void AddNotifications(IServiceCollection services)
    {
        services.AddHttpClient(NtfyNotificationProvider.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AiTaskNotifier/1.0");
        });

        services.AddSingleton<INotificationProvider, NtfyNotificationProvider>();
        services.AddSingleton<IPanelLinkProvider, PanelLinkProvider>();

        // Kod barındırma kanalları: görev sonucu PR/MR'a yorum olarak düşer.
        AddGitCommentClient(services, GitHubCommentProvider.HttpClientName);
        AddGitCommentClient(services, GitLabCommentProvider.HttpClientName);

        services.AddSingleton<INotificationProvider, GitHubCommentProvider>();
        services.AddSingleton<INotificationProvider, GitLabCommentProvider>();

        // Kendi mobil uygulamamız. Yapılandırılmamışsa da kayıtlı: gönderim açıklayıcı bir
        // hatayla düşer, "sağlayıcı yok" yerine neyin eksik olduğu panelde görünür.
        services.AddHttpClient(FcmNotificationProvider.HttpClientName, client =>
            client.Timeout = TimeSpan.FromSeconds(20));
        services.AddSingleton<FcmCredentials>();
        services.AddSingleton<INotificationProvider, FcmNotificationProvider>();
        services.AddSingleton<IPushClientConfigProvider, PushClientConfigProvider>();

        services.AddSingleton<INotificationProviderResolver, NotificationProviderResolver>();
        services.AddHostedService<NotificationDispatcherService>();
    }

    /// <summary>
    /// GitHub/GitLab API istemcisi. Kullanıcı aracısı şart: GitHub başlıksız istekleri
    /// 403 ile geri çeviriyor.
    /// </summary>
    private static void AddGitCommentClient(IServiceCollection services, string name) =>
        services.AddHttpClient(name, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AiTaskNotifier/1.0");
        });
}
