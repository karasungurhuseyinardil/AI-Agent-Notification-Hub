using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Features.Dashboard;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Dashboard uç noktaları.
/// </summary>
public static class DashboardEndpoints
{
    /// <summary>Dashboard uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/api/dashboard")
            .WithTags("Dashboard")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey);

        group.MapGet("/stats", GetStatsAsync)
            .WithName("GetDashboardStats")
            .WithSummary("Panelin tüm sayaçlarını tek istekte döner")
            .RequireAuthorization(AuthorizationPolicies.TaskRead)
            .Produces<DashboardStatsResponse>();

        group.MapGet("/analytics", GetAnalyticsAsync)
            .WithName("GetDashboardAnalytics")
            .WithSummary("Günlük başarı trendi, ortalama süre ve en sık hatalar")
            .WithDescription("Pencere 1-90 gün arasıdır; aralık dışındaki değer kırpılır.")
            .RequireAuthorization(AuthorizationPolicies.TaskRead)
            .Produces<TaskAnalyticsResponse>();

        return app;
    }

    private static async Task<Ok<DashboardStatsResponse>> GetStatsAsync(
        IDashboardService service,
        CancellationToken cancellationToken,
        [FromQuery] int recent = 100) =>
        TypedResults.Ok(await service.GetStatsAsync(recent, cancellationToken).ConfigureAwait(false));

    private static async Task<Ok<TaskAnalyticsResponse>> GetAnalyticsAsync(
        IDashboardService service,
        CancellationToken cancellationToken,
        [FromQuery] int days = 14) =>
        TypedResults.Ok(await service.GetAnalyticsAsync(days, cancellationToken).ConfigureAwait(false));
}
