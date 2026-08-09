using System.Text.Json.Serialization;
using AiTaskNotifier.Api.Authentication;
using AiTaskNotifier.Api.Endpoints;
using AiTaskNotifier.Api.Middleware;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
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
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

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

        AddAuthentication(services, configuration);
        services.AddApiAuthorization();
        services.AddApiRateLimiting();

        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        AddCors(services, configuration);
        AddSwagger(services);

        return services;
    }

    private static void AddAuthentication(IServiceCollection services, IConfiguration configuration)
    {
        var headerName = configuration[$"{SecurityOptions.SectionName}:HeaderName"]
                         ?? ApiKeyAuthenticationDefaults.DefaultHeaderName;

        services
            .AddAuthentication(ApiKeyAuthenticationDefaults.SchemeName)
            .AddScheme<ApiKeyAuthenticationOptions, ApiKeyAuthenticationHandler>(
                ApiKeyAuthenticationDefaults.SchemeName,
                options => options.HeaderName = headerName);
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
