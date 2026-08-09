using System.Reflection;
using AiTaskNotifier.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Kimlik doğrulaması gerektirmeyen bilgi uç noktaları.
/// </summary>
public static class MetaEndpoints
{
    /// <summary>Bilgi uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    /// <param name="redirectRootToSwagger">
    /// Kök adresi Swagger'a yönlendirsin mi. Yönetim paneli uygulamanın içinden servis
    /// ediliyorsa kök panelin olmalıdır; bu durumda <c>false</c> geçilir. Aksi hâlde bu
    /// yönlendirme statik dosya katmanını gölgeler: yönlendirme tablosu ardışık düzenin
    /// başında eşleşir, eşleşen uç nokta varsa statik dosya ara katmanı devreye girmez.
    /// </param>
    public static IEndpointRouteBuilder MapMetaEndpoints(this IEndpointRouteBuilder app, bool redirectRootToSwagger = true)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (redirectRootToSwagger)
        {
            app.MapGet("/", () => TypedResults.Redirect("/swagger"))
                .ExcludeFromDescription();
        }

        app.MapGet("/api/meta", GetMeta)
            .WithTags("Meta")
            .WithName("GetMeta")
            .WithSummary("Sürüm ve kullanılabilir enum değerlerini döner")
            .WithDescription("İstemcilerin geçerli durum/tür adlarını sabit kodlamaması için vardır.")
            .AllowAnonymous();

        return app;
    }

    private static Ok<MetaResponse> GetMeta()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0";

        return TypedResults.Ok(new MetaResponse(
            "AI Task Notifier",
            version,
            Enum.GetNames<TaskRunStatus>(),
            Enum.GetNames<TaskKind>(),
            Enum.GetNames<TaskLogLevel>(),
            Enum.GetNames<NotificationChannel>(),
            Enum.GetNames<NotificationPriority>()));
    }

    /// <summary>Sistem bilgisi yanıtı.</summary>
    /// <param name="Name">Ürün adı.</param>
    /// <param name="Version">Sürüm.</param>
    /// <param name="TaskStatuses">Geçerli görev durumları.</param>
    /// <param name="TaskKinds">Geçerli görev türleri.</param>
    /// <param name="LogLevels">Geçerli log seviyeleri.</param>
    /// <param name="NotificationChannels">Tanımlı bildirim kanalları.</param>
    /// <param name="NotificationPriorities">Geçerli öncelikler.</param>
    public sealed record MetaResponse(
        string Name,
        string Version,
        IReadOnlyList<string> TaskStatuses,
        IReadOnlyList<string> TaskKinds,
        IReadOnlyList<string> LogLevels,
        IReadOnlyList<string> NotificationChannels,
        IReadOnlyList<string> NotificationPriorities);
}
