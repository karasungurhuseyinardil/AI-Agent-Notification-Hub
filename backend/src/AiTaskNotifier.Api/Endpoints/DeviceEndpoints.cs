using AiTaskNotifier.Api.Filters;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Contracts.Devices;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Features.Devices;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>Mobil uygulamanın cihaz kaydı uç noktaları.</summary>
public static class DeviceEndpoints
{
    /// <summary>Cihaz uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapDeviceEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // TaskRead yeter: cihaz yalnızca anahtarın zaten okuyabildiği görevlerin bildirimini alır.
        var group = app.MapGroup("/api/devices")
            .WithTags("Devices")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey)
            .RequireAuthorization(AuthorizationPolicies.TaskRead);

        group.MapGet("/push-config", (IPushClientConfigProvider provider) => TypedResults.Ok(provider.Get()))
            .WithName("GetPushConfig")
            .WithSummary("Mobil uygulamanın Firebase istemci ayarlarını döner");

        group.MapPost("/", RegisterAsync)
            .WithName("RegisterDevice")
            .WithSummary("Telefonu bildirim almak üzere kaydeder")
            .WithDescription("Aynı belirteçle tekrar çağrılabilir; ikinci kayıt oluşmaz.")
            .WithValidation<RegisterDeviceRequest>();

        group.MapDelete("/{id:guid}", UnregisterAsync)
            .WithName("UnregisterDevice")
            .WithSummary("Telefonun kaydını siler")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/test", TestAsync)
            .WithName("TestDevice")
            .WithSummary("Yalnızca bu telefona deneme bildirimi gönderir")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<Ok<DeviceResponse>> RegisterAsync(
        RegisterDeviceRequest request,
        IDeviceService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.RegisterAsync(request, cancellationToken).ConfigureAwait(false));

    private static async Task<NoContent> UnregisterAsync(
        Guid id,
        IDeviceService service,
        CancellationToken cancellationToken)
    {
        await service.UnregisterAsync(id, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<TestProviderResponse>> TestAsync(
        Guid id,
        IDeviceService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.TestAsync(id, cancellationToken).ConfigureAwait(false));
}
