using System.Security.Claims;
using AiTaskNotifier.Api.Authentication;
using AiTaskNotifier.Api.Filters;
using AiTaskNotifier.Application.Contracts.Users;
using AiTaskNotifier.Application.Features.Users;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Kullanıcı yönetim uç noktaları. Yalnızca yönetici rolündeki panel oturumları erişir.
/// </summary>
/// <remarks>
/// Açık kayıt (register) uç noktası bilinçli olarak yok: adres halka açık olduğu için
/// herkesin hesap açabilmesi, panelin tek savunma hattını e-posta doğrulaması olmayan
/// bir forma indirger. Hesaplar yönetici tarafından açılır.
/// </remarks>
public static class UserEndpoints
{
    /// <summary>Kullanıcı uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/api/users")
            .WithTags("Users")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey)

            // Yalnızca oturum: API anahtarı kullanıcı açamaz. Anahtar sızarsa saldırganın
            // yapabileceği en fazla şey görev yazmak olsun, kendine hesap açmak değil.
            .RequireAuthorization(AuthorizationPolicies.Session)
            .RequireAdminRole();

        group.MapGet("/", ListAsync)
            .WithName("ListUsers")
            .WithSummary("Kullanıcıları listeler");

        group.MapPost("/", CreateAsync)
            .WithName("CreateUser")
            .WithSummary("Yeni kullanıcı oluşturur")
            .WithDescription("Parolayı yönetici belirler; kullanıcı ilk girişten sonra Ayarlar'dan değiştirebilir.")
            .WithValidation<CreateUserRequest>()
            .Produces<UserResponse>(StatusCodes.Status201Created);

        group.MapPatch("/{id:guid}", UpdateAsync)
            .WithName("UpdateUser")
            .WithSummary("Kullanıcının adını, rolünü veya etkinliğini değiştirir")
            .WithValidation<UpdateUserRequest>();

        group.MapPost("/{id:guid}/password", ResetPasswordAsync)
            .WithName("ResetUserPassword")
            .WithSummary("Kullanıcının parolasını sıfırlar ve kilidini kaldırır")
            .WithValidation<ResetUserPasswordRequest>();

        return app;
    }

    private static async Task<Ok<IReadOnlyList<UserResponse>>> ListAsync(
        IUserService service,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await service.ListAsync(cancellationToken).ConfigureAwait(false));

    private static async Task<Created<UserResponse>> CreateAsync(
        CreateUserRequest request,
        IUserService service,
        CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken).ConfigureAwait(false);
        return TypedResults.Created($"/api/users/{created.Id}", created);
    }

    private static async Task<Results<Ok<UserResponse>, UnauthorizedHttpResult>> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        IUserService service,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var actingUserId))
        {
            return TypedResults.Unauthorized();
        }

        var updated = await service
            .UpdateAsync(id, request, actingUserId, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(updated);
    }

    private static async Task<NoContent> ResetPasswordAsync(
        Guid id,
        ResetUserPasswordRequest request,
        IUserService service,
        CancellationToken cancellationToken)
    {
        await service.ResetPasswordAsync(id, request, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        userId = Guid.Empty;

        var raw = principal.FindFirstValue(ApiKeyAuthenticationDefaults.UserIdClaimType);

        return !string.IsNullOrWhiteSpace(raw) && Guid.TryParse(raw, out userId);
    }
}
