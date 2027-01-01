using AiTaskNotifier.Api.Filters;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Application.Contracts.ApiKeys;
using AiTaskNotifier.Application.Features.ApiKeys;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// API anahtarı yönetim uç noktaları.
/// </summary>
public static class ApiKeyEndpoints
{
    /// <summary>Anahtar uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapApiKeyEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/api/api-keys")
            .WithTags("ApiKeys")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey)
            .RequireAuthorization(AuthorizationPolicies.Admin);

        group.MapPost("/", CreateAsync)
            .WithName("CreateApiKey")
            .WithSummary("Yeni API anahtarı üretir")
            .WithDescription("Ham anahtar yalnızca bu yanıtta döner; sunucuda hash'i saklanır.")
            .WithValidation<CreateApiKeyRequest>()
            .Produces<CreatedApiKeyResponse>(StatusCodes.Status201Created);

        group.MapGet("/", ListAsync)
            .WithName("ListApiKeys")
            .WithSummary("Anahtarları maskeli listeler");

        group.MapDelete("/{id:guid}", RevokeAsync)
            .WithName("RevokeApiKey")
            .WithSummary("Anahtarı iptal eder");

        // Ayrı grup: yönetici yetkisi istemez. Anahtar yalnızca kendini iptal edebilir; mobil
        // uygulama çıkışta bunu çağırır ki telefonda kalan anahtar işe yaramasın.
        app.MapDelete("/api/api-keys/current", RevokeCurrentAsync)
            .WithTags("ApiKeys")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey)
            .RequireAuthorization(AuthorizationPolicies.TaskRead)
            .WithName("RevokeCurrentApiKey")
            .WithSummary("İsteği yapan anahtarı iptal eder")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }

    private static async Task<Created<CreatedApiKeyResponse>> CreateAsync(
        CreateApiKeyRequest request,
        IApiKeyService service,
        CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken).ConfigureAwait(false);
        return TypedResults.Created($"/api/api-keys/{created.Id}", created);
    }

    private static async Task<Ok<IReadOnlyList<ApiKeyResponse>>> ListAsync(
        IApiKeyService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false));

    private static async Task<NoContent> RevokeCurrentAsync(
        ICurrentActor actor,
        IApiKeyService service,
        CancellationToken cancellationToken)
    {
        var id = actor.ApiKeyId ?? throw new BadRequestException("İstek bir API anahtarıyla yapılmadı.");

        await service.RevokeAsync(id, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RevokeAsync(
        Guid id,
        IApiKeyService service,
        CancellationToken cancellationToken)
    {
        await service.RevokeAsync(id, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }
}
