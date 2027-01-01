using AiTaskNotifier.Api.Endpoints;
using AiTaskNotifier.Api.Extensions;
using AiTaskNotifier.Api.Setup;
using AiTaskNotifier.Application;
using AiTaskNotifier.Infrastructure;
using AiTaskNotifier.Infrastructure.Persistence;
using AiTaskNotifier.Infrastructure.Security;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration.Memory;
using Microsoft.Extensions.FileProviders;
using System.Data.Common;
using Serilog;
using Serilog.Settings.Configuration;

// Yapılandırma okunmadan önce oluşan hatalar da görünsün diye önyükleme günlükçüsü.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    // Taşınabilir dağıtımda veritabanı, günlük ve yapılandırma yolları exe'ye göre
    // çözülmeli: kullanıcı exe'yi başka bir klasörden çalıştırdığında (kısayol, terminal,
    // Görev Zamanlayıcı) çalışma dizini exe'nin klasörü olmayabilir ve boş bir veritabanı
    // ile yepyeni bir API anahtarı oluşur. İşaret dosyasını yayım script'i koyar; geliştirme
    // derlemesinde bulunmaz, orada çalışma dizini proje klasörü olarak kalır.
    var isPortable = File.Exists(Path.Combine(AppContext.BaseDirectory, "atn.portable"));

    if (isPortable)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
    }

    var builder = WebApplication.CreateBuilder(args);

    // Gömülü varsayılanlar en düşük önceliğe (0. kaynak) yerleştirilir: exe'nin yanındaki
    // appsettings.json, ortam değişkenleri ve komut satırı bunları ezmeye devam etsin.
    // Tek dosya yayımında exe'nin yanında hiçbir yapılandırma dosyası olmadığı için bu
    // kaynak devreye girer.
    //
    // Akış doğrudan JsonStreamConfigurationSource'a verilmiyor: ConfigurationManager her
    // kaynak eklendiğinde tüm kaynakları yeniden yükler ve tüketilmiş akış ikinci turda
    // "Stream was not readable" ile patlar. Bir kez okuyup düz anahtar/değer listesine
    // çeviriyoruz; bellek kaynağı kaç kez yeniden yüklenirse yüklensin aynı veriyi verir.
    var overrides = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

    using (var defaults = typeof(Program).Assembly.GetManifestResourceStream("appsettings.defaults.json"))
    {
        if (defaults is not null)
        {
            var embedded = new ConfigurationBuilder().AddJsonStream(defaults).Build();

            foreach (var setting in embedded.AsEnumerable().Where(entry => entry.Value is not null))
            {
                overrides[setting.Key] = setting.Value;
            }
        }
    }

    if (isPortable)
    {
        // Taşınabilir sürüm Production ortamında ama düz HTTP üzerinde çalışır. Güvenli
        // çerez varsayılanı burada açık kalsaydı ve kullanıcı bir panel hesabı tanımlasaydı,
        // tarayıcı çerezi hiç saklamaz ve giriş hatasız biçimde başarısız olurdu.
        overrides[$"{SecurityOptions.SectionName}:UseSecureCookies"] = "false";
    }

    if (overrides.Count > 0)
    {
        builder.Configuration.Sources.Insert(0, new MemoryConfigurationSource { InitialData = overrides });
    }

    // Barındırma platformları (Render, Fly, Cloud Run) dinlenecek portu PORT ile bildirir
    // ve kapsayıcının dışarıdan erişilebilmesi için 0.0.0.0'a bağlanmak şarttır.
    //
    // Bunu ASPNETCORE_URLS ile yapmak yetmiyor: o değer *host* yapılandırmasına yazılır,
    // appsettings.json ise onun üstüne binen *uygulama* yapılandırmasıdır. Yani
    // appsettings.json'daki "Urls" (localhost:5130) ortam değişkenini eziyor ve kapsayıcı
    // yalnızca kendi içinden erişilebilir hâle geliyordu — platform açık port göremediği
    // için dağıtım "no open ports detected" ile takılıyordu.
    //
    // Kaynak sona eklenir; en son eklenen kaynak kazanır ve appsettings.json'ı geçersiz kılar.
    // Satır yalnızca PORT tanımlıysa çalışır, yerel ve taşınabilir kurulum 5130'da kalır.
    var listenPort = Environment.GetEnvironmentVariable("PORT");

    if (!string.IsNullOrWhiteSpace(listenPort))
    {
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Urls"] = $"http://0.0.0.0:{listenPort.Trim()}",
        });
    }

    // preserveStaticLogger: statik Log.Logger dondurulmaz. Tümleşik testler aynı süreçte
    // birden fazla uygulama örneği kurar; dondurulmuş günlükçü ikinci örnekte
    // "The logger is already frozen" ile patlar. Statik günlükçü yalnızca önyükleme ve
    // ölümcül hata satırları için kullanılıyor, uygulama günlüğü DI üzerinden akıyor.
    // Serilog, yapılandırmadaki sink adlarını çözmek için normalde yüklü derlemeleri tarar.
    // Tek dosya yayımında tarayacak dosya yoktur ve uygulama "No Serilog:Using configuration
    // section is defined and no Serilog assemblies were found." ile açılışta ölür. Sink'leri
    // taşıyan derlemeleri açıkça bildiriyoruz.
    var serilogAssemblies = new ConfigurationReaderOptions(
        typeof(ConsoleLoggerConfigurationExtensions).Assembly,
        typeof(FileLoggerConfigurationExtensions).Assembly,
        typeof(SerilogApplicationBuilderExtensions).Assembly);

    builder.Host.UseSerilog(
        (context, services, configuration) => configuration
            .ReadFrom.Configuration(context.Configuration, serilogAssemblies)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext(),
        preserveStaticLogger: true);

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddApi(builder.Configuration, builder.Environment);

    var app = builder.Build();

    // Port kontrolünden önce: servis çalışırken de kullanılabilsin.
    if (PasswordResetCommand.IsRequested(args))
    {
        return await PasswordResetCommand.RunAsync(
            app.Services, args.ElementAtOrDefault(1), PasswordResetCommand.AskOnConsole, Console.Out);
    }

    // Taşınabilir kipte ikinci kopya: port zaten dinleniyorsa uygulama "address already in
    // use" ile ölür ve pencere kapanır — kullanıcı hiçbir şey anlamaz. Bunun yerine çalışan
    // kopyanın paneli açılır. Kontrol veritabanından önce: aynı SQLite dosyasına ikinci bir
    // migration turu açmak dosyayı kilitli bulurdu.
    var listenUrl = app.Configuration["Urls"] ?? "http://localhost:5130";

    if (isPortable && PortGuard.IsPortInUse(listenUrl))
    {
        Log.Information(
            "AI Task Notifier zaten çalışıyor ({Url}). Panel açılıyor, bu kopya kapanıyor.",
            listenUrl);

        PortGuard.OpenExisting(listenUrl);
        return 0;
    }

    // `dotnet swagger tofile` uygulamayı yalnızca kurar, dinletmez. Migration ve seed o
    // sırada çalışırsa komutun çalıştığı dizinde boş bir veritabanı ve gereksiz bir
    // bootstrap API anahtarı oluşur; belge üretirken bu adım atlanır.
    DatabaseInitializationResult initialization = new(null, null);

    if (!string.Equals(Environment.GetEnvironmentVariable("ATN_SKIP_DB_INIT"), "1", StringComparison.Ordinal))
    {
        initialization = await InitializeDatabaseAsync(app);
    }

    // Render, Fly gibi platformlarda uygulama bir ters vekilin arkasında çalışır ve
    // TCP bağlantısı hep vekilden gelir. Bu satır olmadan hız sınırı tüm dünyayı tek
    // bir IP sanır, denetim kaydı da gerçek istemciyi göremez. Vekilin IP'si platforma
    // göre değiştiği için bilinen ağ/vekil listesi boşaltılıyor: doğrudan internete
    // açılan bir kuruluma bu ayar açılırsa istemci başlığı taklit edebilir, bu yüzden
    // varsayılan olarak yalnızca yapılandırmayla etkinleşir.
    if (app.Configuration.GetValue("Hosting:UseForwardedHeaders", defaultValue: false))
    {
        var forwarded = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1,
        };

        forwarded.KnownNetworks.Clear();
        forwarded.KnownProxies.Clear();

        app.UseForwardedHeaders(forwarded);
    }

    app.UseExceptionHandler();
    app.UseSerilogRequestLogging();

    // Yönetim paneli uygulamanın içinden servis edilir: panel ile API aynı kökene düşer,
    // ayrı bir web sunucusuna gerek kalmaz. Taşınabilir tek dosya dağıtımı buna dayanır.
    // Kaynak depoda panel derlemesi yoktur (scripts/build-portable.ps1 yayım sırasında
    // gömer), bu yüzden koşula bağlı: yoksa uygulama yalnızca API olarak çalışır.
    var panelProvider = ResolvePanelFileProvider(app.Environment);
    var panelServed = panelProvider is not null;

    if (panelProvider is not null)
    {
        // Fallback ve statik dosya katmanı aynı kaynağı görsün: MapFallbackToFile ortamın
        // WebRootFileProvider'ını okur, UseStaticFiles ise kendi seçeneklerini.
        app.Environment.WebRootFileProvider = panelProvider;
        app.UseStaticFiles(new StaticFileOptions { FileProvider = panelProvider });
    }

    app.UseCors(ApiServiceCollectionExtensions.CorsPolicyName);
    app.UseAuthentication();
    app.UseRateLimiter();
    app.UseAuthorization();

    // Swagger tüm uç noktaları ve şemaları anonim olarak listeler; sunucuya açılan kurulumda
    // kapalıdır. Ayar açıkça verilmişse ortamı ezer, verilmemişse yalnızca geliştirmede açılır.
    var swaggerEnabled = app.Configuration.GetValue<bool?>("Swagger:AlwaysOn")
        ?? app.Environment.IsDevelopment();

    if (swaggerEnabled)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "AI Task Notifier API v1");
            options.DocumentTitle = "AI Task Notifier API";
        });
    }

    // Panel servis ediliyorsa kök adres panele aittir; Swagger yönlendirmesi kurulmaz.
    // Swagger kapalıyken de kurulmaz: yönlendirme yalnızca 404'e çıkardı.
    app.MapMetaEndpoints(redirectRootToSwagger: !panelServed && swaggerEnabled);
    app.MapAuthEndpoints();
    app.MapUserEndpoints();
    app.MapTaskEndpoints();
    app.MapTaskStreamEndpoint();
    app.MapDashboardEndpoints();
    app.MapNotificationEndpoints();
    app.MapDeviceEndpoints();
    app.MapApiKeyEndpoints();
    app.MapBackupEndpoints();
    app.MapMetricsEndpoints();

    // Liveness: süreç ayakta mı. Hiçbir kontrol çalıştırmaz, bağımlılığa takılmaz.
    app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false })
        .AllowAnonymous()
        .WithTags("Health");

    // Readiness: veritabanı erişilebilir mi.
    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready"),
    }).AllowAnonymous().WithTags("Health");

    // Panelin istemci tarafı yönlendiricisi gerçek yol kullanıyor: /tasks/<id> adresi
    // yenilendiğinde sunucuya düşer. Eşleşmeyen GET istekleri index.html'e döner ki
    // React router yolu kendisi çözsün. Fallback en düşük öncelikli eşleşmedir;
    // /api, /swagger ve /health bu satırdan etkilenmez.
    if (panelServed)
    {
        app.MapFallbackToFile("index.html").AllowAnonymous();
    }

    // Taşınabilir sürümün ilk açılışı: hook'ları bağla, oturum açılışı görevlerini kaydet,
    // paneli aç. Uygulama dinlemeye başladıktan sonra ayrı görevde çalışır — başlangıç
    // olayı bloklanmaz, panel açıldığında tarayıcı çalışan paneli görür.
    if (FirstRunInstaller.ShouldRun(isPortable))
    {
        var panelUrl = PortGuard.ResolveBrowserUrl(listenUrl);

        app.Lifetime.ApplicationStarted.Register(() =>
        {
            _ = Task.Run(() =>
            {
                var logger = app.Services.GetRequiredService<ILogger<FirstRunInstaller>>();

                try
                {
                    new FirstRunInstaller(logger).Run(panelUrl, initialization);
                }
                catch (Exception exception)
                {
                    logger.LogWarning(exception, "İlk kurulum beklenmedik hata ile sonlandı.");
                }
            });
        });
    }

    Log.Information("AI Task Notifier başlatılıyor. Ortam: {Environment}", app.Environment.EnvironmentName);

    if (panelServed)
    {
        Log.Information("Yönetim paneli: {Url}", app.Configuration["Urls"] ?? "http://localhost:5130");
    }

    await app.RunAsync();
    return 0;
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Uygulama başlatılamadı.");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

// Panel dosyalarını nereden okuyacağımıza karar verir. Önce derlemeye gömülü wwwroot
// denenir (tek dosya yayımı); yoksa exe'nin yanındaki fiziksel klasöre bakılır (klasörlü
// yayım ve geliştirme). Hiçbiri yoksa null döner ve panel servis edilmez.
static IFileProvider? ResolvePanelFileProvider(IWebHostEnvironment environment)
{
    try
    {
        var embedded = new ManifestEmbeddedFileProvider(typeof(Program).Assembly, "wwwroot");

        if (embedded.GetFileInfo("index.html").Exists)
        {
            return embedded;
        }
    }
    catch (InvalidOperationException)
    {
        // Manifest üretilmemiş ya da boş — gömülü panel yok, fiziksel klasöre düşülür.
    }

    var webRoot = environment.WebRootPath;

    return !string.IsNullOrEmpty(webRoot) && File.Exists(Path.Combine(webRoot, "index.html"))
        ? new PhysicalFileProvider(webRoot)
        : null;
}

// Açılışta migration'ları uygular ve ilk kayıtları (API anahtarı, ntfy kanalı) oluşturur.
static async Task<DatabaseInitializationResult> InitializeDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();

    try
    {
        return await initializer.InitializeAsync(CancellationToken.None);
    }
    catch (DbException exception) when (IsUnknownPoolerTenant(exception))
    {
        // Supavisor (Supabase havuzlayıcısı) bu hatayı parola hatasından ayırt edilemeyen
        // ham bir yığın izi olarak döndürüyor. Ayırt edici olan şu: kullanıcı adı değil
        // proje bulunamıyor, yani dizedeki ref ya da havuzlayıcı kümesi yanlış. Ham izi
        // okuyan kullanıcı parolayı sıfırlamaya çalışıp saatler kaybediyor.
        Log.Fatal(
            "Veritabanına bağlanılamadı: havuzlayıcı bağlantı dizesindeki projeyi tanımıyor. "
            + "Persistence__ConnectionString değerini Supabase panelindeki "
            + "Project Settings > Database > Connection string > .NET sekmesinden yeniden kopyalayın. "
            + "Host'un başındaki küme adı projeye göre değişir (aws-0-<bölge> / aws-1-<bölge>) ve "
            + "Username tam olarak postgres.<ref> olmalıdır. Proje silinmiş ya da askıya alınmışsa "
            + "aynı hata alınır: db.<ref>.supabase.co adresi çözülmüyorsa proje artık yoktur.");

        throw;
    }
}

// Hatanın "havuzlayıcı bu projeyi tanımıyor" durumu olup olmadığını söyler. Supavisor
// bunu standart bir SqlState ile değil, kendi XX000 (internal_error) kodu ve metniyle
// bildirdiği için ayrım metinden yapılıyor.
static bool IsUnknownPoolerTenant(DbException exception) =>
    exception.SqlState == "XX000"
    && exception.Message.Contains("tenant/user", StringComparison.OrdinalIgnoreCase)
    && exception.Message.Contains("not found", StringComparison.OrdinalIgnoreCase);

/// <summary>
/// Tümleşik testlerin <c>WebApplicationFactory&lt;Program&gt;</c> ile bu derlemeyi
/// hedefleyebilmesi için gereken açık giriş noktası tipi.
/// </summary>
public partial class Program;
