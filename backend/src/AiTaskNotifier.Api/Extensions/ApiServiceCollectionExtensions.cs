using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using AiTaskNotifier.Api.Authentication;
using AiTaskNotifier.Api.Endpoints;
using AiTaskNotifier.Api.Middleware;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Features.Auth;
using AiTaskNotifier.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;

namespace AiTaskNotifier.Api.Extensions;

/// <summary>
/// API katmanının servis kayıtları.
/// </summary>
public static class ApiServiceCollectionExtensions
{
    /// <summary>CORS politikası adı.</summary>
    public const string CorsPolicyName = "web-panel";

    /// <summary>API'ye özgü servisleri kaydeder.</summary>
    /// <param name="services">Servis koleksiyonu.</param>
    /// <param name="configuration">Yapılandırma.</param>
    /// <param name="environment">Barındırma ortamı; çerez güvenlik kipini belirler.</param>
    public static IServiceCollection AddApi(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentActor, HttpContextCurrentActor>();

        // Enum'lar dışarıya metin olarak açılıyor: agent'lar "Succeeded" yazabilsin,
        // sayısal değer ezberlemek zorunda kalmasın.
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });

        // Swashbuckle'ın şema çözümleyicisi minimal API'nin ConfigureHttpJsonOptions
        // ayarlarını görmez; seçenekleri MVC'nin JsonOptions'ından okur. Aynı ayarları
        // oraya da yazmazsak swagger.json enum'ları sayı (0,1,2) olarak tarif eder,
        // gerçek yanıt ise metin döner — üretilen istemci tipleri yanlış olur.
        services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
        {
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });

        AddAuthentication(services, configuration, environment);
        services.AddApiAuthorization();
        services.AddApiRateLimiting();

        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        AddCors(services, configuration);
        AddSwagger(services);

        return services;
    }

    /// <summary>Seçici şemanın adı; gerçek bir doğrulama yapmaz, isteği doğru şemaya yollar.</summary>
    private const string SelectorSchemeName = "ApiKeyOrSession";

    private static void AddAuthentication(
        IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        services
            .AddAuthentication(SelectorSchemeName)

            // Denetim kaydı ve HttpContext.User tek bir varsayılan şemadan doldurulur.
            // Agent istekleri X-Api-Key taşır, panel istekleri taşımaz; seçici bu ayrımı
            // yapmasaydı panel oturumu HttpContext.User'a hiç yansımazdı.
            .AddPolicyScheme(SelectorSchemeName, SelectorSchemeName, options =>
                options.ForwardDefaultSelector = context =>
                {
                    var headerName = context.RequestServices
                        .GetRequiredService<IOptions<SecurityOptions>>().Value.HeaderName;

                    return context.Request.Headers.ContainsKey(headerName)
                        ? ApiKeyAuthenticationDefaults.SchemeName
                        : SessionAuthenticationDefaults.SchemeName;
                })

            .AddScheme<ApiKeyAuthenticationOptions, ApiKeyAuthenticationHandler>(
                ApiKeyAuthenticationDefaults.SchemeName,
                configureOptions: null)

            .AddCookie(SessionAuthenticationDefaults.SchemeName);

        // Seçenekler kayıt anında değil çözülürken okunur. Kayıt anında okumak, sonradan
        // eklenen yapılandırma kaynaklarını (ortam değişkenleri, test geçersiz kılmaları)
        // görünmez kılardı — Infrastructure katmanında aynı tuzağa bir kez düşülmüştü.
        services.AddOptions<ApiKeyAuthenticationOptions>(ApiKeyAuthenticationDefaults.SchemeName)
            .Configure<IOptions<SecurityOptions>>((options, security) =>
                options.HeaderName = security.Value.HeaderName);

        services.AddOptions<CookieAuthenticationOptions>(SessionAuthenticationDefaults.SchemeName)
            .Configure<IOptions<SecurityOptions>>((options, security) =>
                ConfigureSessionCookie(options, security.Value, environment));
    }

    private static void ConfigureSessionCookie(
        CookieAuthenticationOptions options,
        SecurityOptions security,
        IWebHostEnvironment environment)
    {
        // Üretimde çerez yalnızca HTTPS üzerinden gider ve __Host- önekiyle kilitlenir.
        // Düz HTTP dinleyen kurulumlarda (geliştirme, yerel taşınabilir sürüm) bu kapatılır;
        // aksi hâlde tarayıcı çerezi hiç saklamaz ve giriş sessizce başarısız olur.
        var secureCookie = security.UseSecureCookies ?? !environment.IsDevelopment();

        options.Cookie.Name = secureCookie
            ? SessionAuthenticationDefaults.CookieName
            : SessionAuthenticationDefaults.InsecureCookieName;

        options.Cookie.HttpOnly = true;
        options.Cookie.Path = "/";
        options.Cookie.SecurePolicy = secureCookie
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;

        // Strict: çerez başka bir sitenin başlattığı isteklere hiç eklenmez. Panel ile API
        // aynı kökende olduğu için bu kısıt hiçbir akışı bozmuyor ve CSRF'i belirteç
        // kurgusuna gerek kalmadan kapatıyor.
        options.Cookie.SameSite = SameSiteMode.Strict;

        options.ExpireTimeSpan = TimeSpan.FromDays(Math.Max(1, security.SessionLifetimeDays));
        options.SlidingExpiration = true;

        // Varsayılan davranış giriş sayfasına 302 atmaktır; tüketici bir SPA olduğu için
        // durum kodu dönmek gerekiyor, yoksa fetch yönlendirmeyi izleyip HTML alır ve
        // JSON bekleyen istemci anlamsız hata verir.
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };

        // Pasife alınan hesapların ya da parolası değişen/sıfırlanan kullanıcıların mevcut
        // çerezleri 14 gün boyunca geçerli kalmamalı: her istekte hesap durumu ve parola
        // damgası veritabanından doğrulanır.
        options.Events.OnValidatePrincipal = async context =>
        {
            var rawUserId = context.Principal?.FindFirstValue(ApiKeyAuthenticationDefaults.UserIdClaimType)
                            ?? context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var claimStamp = context.Principal?.FindFirstValue(ApiKeyAuthenticationDefaults.SessionStampClaimType);

            if (!Guid.TryParse(rawUserId, out var userId) || string.IsNullOrEmpty(claimStamp))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(SessionAuthenticationDefaults.SchemeName).ConfigureAwait(false);
                return;
            }

            var auth = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
            var expectedStamp = await auth
                .GetSessionStampAsync(userId, context.HttpContext.RequestAborted)
                .ConfigureAwait(false);

            var valid = expectedStamp is not null
                        && CryptographicOperations.FixedTimeEquals(
                            Encoding.UTF8.GetBytes(expectedStamp),
                            Encoding.UTF8.GetBytes(claimStamp));

            if (!valid)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(SessionAuthenticationDefaults.SchemeName).ConfigureAwait(false);
            }
        };
    }

    private static void AddCors(IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                      ?? ["http://localhost:5173", "http://localhost:3000"];

        services.AddCors(options => options.AddPolicy(CorsPolicyName, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()));
    }

    private static void AddSwagger(IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();

        services.AddSwaggerGen(options =>
        {
            // OpenAPI 3.0'da bir `$ref`'in yanındaki anahtarlar yok sayılır; Swashbuckle bu
            // yüzden `TaskRunSummaryResponse? LongestTask` gibi alanların nullable ve
            // açıklama bilgisini düşürür ve alan zorunluymuş gibi görünür. Bu seçenek
            // referansı `allOf` içine alarak bilgiyi korur — üretilen istemci tiplerinin
            // "her zaman dolu" yalanı söylememesi buna bağlı.
            options.UseAllOfToExtendReferenceSchemas();

            // Swashbuckle varsayılanı her referans tipini nullable sayar. Çözüm katmanları
            // <Nullable>enable</Nullable> ile derleniyor; C# imzasındaki `string` ile
            // `string?` ayrımı şemaya da yansısın ki istemci gereksiz null kontrolüne
            // boğulmasın, gerçekten null olabilen alanı da kaçırmasın.
            options.SupportNonNullableReferenceTypes();

            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "AI Task Notifier API",
                Version = "v1",
                Description =
                    "AI agent görevlerini kaydeder ve durum değişimlerinde telefona bildirim gönderir. " +
                    "Tüm uç noktalar X-Api-Key başlığı ile korunur.",
            });

            options.AddSecurityDefinition(ApiKeyAuthenticationDefaults.SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = ApiKeyAuthenticationDefaults.DefaultHeaderName,
                Description = "API anahtarınızı buraya yapıştırın.",
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = ApiKeyAuthenticationDefaults.SchemeName,
                    },
                }] = Array.Empty<string>(),
            });

            var xmlFiles = Directory.GetFiles(AppContext.BaseDirectory, "AiTaskNotifier.*.xml");

            foreach (var xmlFile in xmlFiles)
            {
                options.IncludeXmlComments(xmlFile, includeControllerXmlComments: true);
            }
        });
    }
}
