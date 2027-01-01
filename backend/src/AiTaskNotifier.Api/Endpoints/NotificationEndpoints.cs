using AiTaskNotifier.Api.Filters;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Features.Notifications;
using AiTaskNotifier.Domain.Enums;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Bildirim ve kanal uç noktaları.
/// </summary>
public static class NotificationEndpoints
{
    /// <summary>Bildirim uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/api/notifications")
            .WithTags("Notifications")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey);

        group.MapPost("/", SendAsync)
            .WithName("SendNotification")
            .WithSummary("Serbest içerikli bildirimi kuyruğa alır")
            .WithValidation<SendNotificationRequest>()
            .RequireAuthorization(AuthorizationPolicies.NotificationSend)
            .Produces<IReadOnlyList<NotificationResponse>>(StatusCodes.Status202Accepted);

        group.MapGet("/", QueryAsync)
            .WithName("ListNotifications")
            .WithSummary("Bildirim geçmişini sayfalı döner")
            .RequireAuthorization(AuthorizationPolicies.TaskRead);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteNotification")
            .WithSummary("Bildirim geçmişinden tek kaydı siler")
            // Görev silmekle aynı yetki: görevi silen anahtar bildirimlerini de zaten siliyor.
            .RequireAuthorization(AuthorizationPolicies.TaskWrite)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/", ClearHistoryAsync)
            .WithName("ClearNotificationHistory")
            .WithSummary("Bildirim geçmişini toptan temizler")
            .WithDescription("Gönderilmeyi bekleyen kayıtlar korunur; yalnızca sonuçlanmışlar silinir.")
            .RequireAuthorization(AuthorizationPolicies.NotificationSend);

        group.MapPost("/test", TestAsync)
            .WithName("TestNotificationProvider")
            .WithSummary("Kanalı canlı test eder")
            .WithDescription("Kuyruğu atlar, sağlayıcıyı doğrudan çağırır; yapılandırma hatası anında görünür.")
            .WithValidation<TestProviderRequest>()
            .RequireAuthorization(AuthorizationPolicies.NotificationSend)
            .Produces<TestProviderResponse>();

        group.MapGet("/providers", GetProviders)
            .WithName("ListNotificationProviders")
            .WithSummary("Kayıtlı bildirim sağlayıcılarını döner")
            .RequireAuthorization(AuthorizationPolicies.TaskRead);

        var channels = group.MapGroup("/channels");

        channels.MapGet("/", GetChannelsAsync)
            .WithName("ListNotificationChannels")
            .WithSummary("Kanal yapılandırmalarını döner")
            .RequireAuthorization(AuthorizationPolicies.TaskRead);

        channels.MapPost("/", CreateChannelAsync)
            .WithName("CreateNotificationChannel")
            .WithSummary("Kanal yapılandırması oluşturur")
            .WithValidation<SaveNotificationChannelRequest>()
            .RequireAuthorization(AuthorizationPolicies.Admin)
            .Produces<NotificationChannelResponse>(StatusCodes.Status201Created);

        channels.MapPut("/{id:guid}", UpdateChannelAsync)
            .WithName("UpdateNotificationChannel")
            .WithSummary("Kanal yapılandırmasını günceller")
            .WithValidation<SaveNotificationChannelRequest>()
            .RequireAuthorization(AuthorizationPolicies.Admin);

        channels.MapDelete("/{id:guid}", DeleteChannelAsync)
            .WithName("DeleteNotificationChannel")
            .WithSummary("Kanal yapılandırmasını siler")
            .RequireAuthorization(AuthorizationPolicies.Admin);

        return app;
    }

    private static async Task<Accepted<IReadOnlyList<NotificationResponse>>> SendAsync(
        SendNotificationRequest request,
        INotificationService service,
        CancellationToken cancellationToken)
    {
        var result = await service.SendAsync(request, cancellationToken).ConfigureAwait(false);
        return TypedResults.Accepted("/api/notifications", result);
    }

    private static async Task<Ok<PagedResult<NotificationResponse>>> QueryAsync(
        INotificationService service,
        CancellationToken cancellationToken,
        [FromQuery] NotificationChannel? channel = null,
        [FromQuery] NotificationDeliveryStatus? status = null,
        [FromQuery] Guid? taskRunId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        var query = new NotificationQueryParameters
        {
            Channel = channel,
            Status = status,
            TaskRunId = taskRunId,
            Page = page,
            PageSize = pageSize,
        };

        return TypedResults.Ok(await service.QueryAsync(query, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<NoContent> DeleteAsync(
        Guid id,
        INotificationService service,
        CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<ClearNotificationsResponse>> ClearHistoryAsync(
        INotificationService service,
        CancellationToken cancellationToken)
    {
        var deleted = await service.ClearHistoryAsync(cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(new ClearNotificationsResponse(deleted));
    }

    private static async Task<Ok<TestProviderResponse>> TestAsync(
        TestProviderRequest request,
        INotificationService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.TestAsync(request, cancellationToken).ConfigureAwait(false));

    private static Ok<IReadOnlyList<NotificationChannel>> GetProviders(INotificationProviderResolver resolver) =>
        TypedResults.Ok(resolver.SupportedChannels);

    private static async Task<Ok<IReadOnlyList<NotificationChannelResponse>>> GetChannelsAsync(
        INotificationService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.GetChannelsAsync(cancellationToken).ConfigureAwait(false));

    private static async Task<Created<NotificationChannelResponse>> CreateChannelAsync(
        SaveNotificationChannelRequest request,
        INotificationService service,
        CancellationToken cancellationToken)
    {
        var channel = await service.CreateChannelAsync(request, cancellationToken).ConfigureAwait(false);
        return TypedResults.Created($"/api/notifications/channels/{channel.Id}", channel);
    }

    private static async Task<Ok<NotificationChannelResponse>> UpdateChannelAsync(
        Guid id,
        SaveNotificationChannelRequest request,
        INotificationService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.UpdateChannelAsync(id, request, cancellationToken).ConfigureAwait(false));

    private static async Task<NoContent> DeleteChannelAsync(
        Guid id,
        INotificationService service,
        CancellationToken cancellationToken)
    {
        await service.DeleteChannelAsync(id, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }
}
