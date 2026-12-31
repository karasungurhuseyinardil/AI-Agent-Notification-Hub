using System.Security.Claims;
using AiTaskNotifier.Api.Authentication;
using AiTaskNotifier.Api.Filters;
using AiTaskNotifier.Application.Contracts.Auth;
using AiTaskNotifier.Application.Features.Auth;
using AiTaskNotifier.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Panel oturumu uç noktaları.
/// </summary>
public static class AuthEndpoints
{
    /// <summary>Oturum uç noktalarını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var group = app.MapGroup("/api/auth")
            .WithTags("Auth")
            .RequireRateLimiting(RateLimitPolicies.PerApiKey);

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithName("Login")
            .WithSummary("Panel oturumu açar")
            .WithDescription("Başarılıysa httpOnly oturum çerezi yazar. Agent'lar bunu kullanmaz; onlar X-Api-Key ile gelir.")
            .WithValidation<LoginRequest>()
            .Produces<CurrentUserResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/register", RegisterAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithName("Register")
            .WithSummary("Yeni hesap açar ve oturumu başlatır")
            .WithDescription(
                "Kayıt açıkken herkes hesap açabilir. Açılan hesap her zaman Member rolündedir " +
                "ve yalnızca kendi verisini görür.")
            .WithValidation<RegisterRequest>()
            .Produces<CurrentUserResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost("/forgot-password", ForgotPasswordAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithName("ForgotPassword")
            .WithSummary("Parola sıfırlama bağlantısı gönderir")
            .WithDescription(
                "Adres kayıtlı olmasa da 204 döner; farklı davranmak kayıtlı e-postaları " +
                "sorgulamaya yarardı.")
            .WithValidation<ForgotPasswordRequest>();

        group.MapPost("/reset-password", ResetPasswordAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .WithName("ResetPassword")
            .WithSummary("Sıfırlama belirteciyle yeni parolayı ayarlar")
            .WithValidation<ResetPasswordRequest>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/status", GetStatusAsync)
            .AllowAnonymous()
            .WithName("GetAuthStatus")
            .WithSummary("Panelin giriş ekranı göstermesi gerekip gerekmediğini söyler")
            .WithDescription("Hiç kullanıcı tanımlanmamışsa panel eski gibi API anahtarıyla çalışır.");

        group.MapPost("/logout", (Delegate)LogoutAsync)
            .AllowAnonymous()
            .WithName("Logout")
            .WithSummary("Oturumu kapatır")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/me", GetMeAsync)
            .RequireAuthorization(AuthorizationPolicies.Session)
            .WithName("GetCurrentUser")
            .WithSummary("Oturum açmış kullanıcıyı döner")
            .Produces<CurrentUserResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/change-password", ChangePasswordAsync)
            .RequireAuthorization(AuthorizationPolicies.Session)
            .WithName("ChangePassword")
            .WithSummary("Oturum açmış kullanıcının parolasını değiştirir")
            .WithValidation<ChangePasswordRequest>()
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<Results<Ok<CurrentUserResponse>, UnauthorizedHttpResult>> LoginAsync(
        LoginRequest request,
        IAuthService service,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var user = await service.SignInAsync(request, cancellationToken).ConfigureAwait(false);

        if (user is null)
        {
            // Tek bir hata: "kullanıcı yok" ile "parola yanlış" ayrımı, kayıtlı
            // e-postaları taramaya yarardı.
            return TypedResults.Unauthorized();
        }

        await IssueSessionAsync(context, service, user, cancellationToken).ConfigureAwait(false);

        return TypedResults.Ok(user);
    }

    private static async Task<Ok<CurrentUserResponse>> RegisterAsync(
        RegisterRequest request,
        IAuthService service,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var user = await service.RegisterAsync(request, cancellationToken).ConfigureAwait(false);

        // Kayıttan sonra ayrıca giriş yaptırmıyoruz; kullanıcı doğrudan panele düşer.
        await IssueSessionAsync(context, service, user, cancellationToken).ConfigureAwait(false);

        return TypedResults.Ok(user);
    }

    private static async Task<NoContent> ForgotPasswordAsync(
        ForgotPasswordRequest request,
        IAuthService service,
        CancellationToken cancellationToken)
    {
        await service.RequestPasswordResetAsync(request, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> ResetPasswordAsync(
        ResetPasswordRequest request,
        IAuthService service,
        CancellationToken cancellationToken)
    {
        await service.ResetPasswordAsync(request, cancellationToken).ConfigureAwait(false);
        return TypedResults.NoContent();
    }

    /// <summary>Oturum çerezini yazar. Giriş ve kayıt aynı talep kümesini üretir.</summary>
    private static async Task IssueSessionAsync(
        HttpContext context,
        IAuthService service,
        CurrentUserResponse user,
        CancellationToken cancellationToken)
    {
        var stamp = await service.GetSessionStampAsync(user.Id, cancellationToken).ConfigureAwait(false);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email),
            new(ApiKeyAuthenticationDefaults.UserIdClaimType, user.Id.ToString()),
            new(ApiKeyAuthenticationDefaults.RoleClaimType, user.Role.ToString()),
        };

        if (!string.IsNullOrEmpty(stamp))
        {
            claims.Add(new Claim(ApiKeyAuthenticationDefaults.SessionStampClaimType, stamp));
        }

        // Panel kullanıcısı tüm yetkilere sahiptir; yetki politikaları API anahtarı
        // kapsamları üzerinden yazıldığı için aynı talepleri buraya da koyuyoruz.
        foreach (var scope in Enum.GetValues<ApiKeyScope>())
        {
            if (scope != ApiKeyScope.None)
            {
                claims.Add(new Claim(ApiKeyAuthenticationDefaults.ScopeClaimType, scope.ToString()));
            }
        }

        var identity = new ClaimsIdentity(claims, SessionAuthenticationDefaults.SchemeName);

        await context.SignInAsync(
            SessionAuthenticationDefaults.SchemeName,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true }).ConfigureAwait(false);
    }

    private static async Task<Ok<AuthStatusResponse>> GetStatusAsync(
        IAuthService service,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var loginRequired = await service.IsLoginRequiredAsync(cancellationToken).ConfigureAwait(false);
        var registrationOpen = await service.IsRegistrationOpenAsync(cancellationToken).ConfigureAwait(false);

        // Yalnızca oturum çerezi sınanır: istekte X-Api-Key başlığı bulunsa bile
        // çerezsiz bir istemci "oturum açık" sayılmamalı, pasif kullanıcılar da
        // çerez doğrulamasında elenmelidir.
        var session = loginRequired
            ? await context.AuthenticateAsync(SessionAuthenticationDefaults.SchemeName).ConfigureAwait(false)
            : AuthenticateResult.NoResult();

        var signedIn = session.Succeeded
                       && session.Principal is not null
                       && TryGetUserId(session.Principal, out _);

        return TypedResults.Ok(new AuthStatusResponse(
            loginRequired,
            signedIn,
            registrationOpen,
            service.IsPasswordResetEnabled));
    }

    private static async Task<IResult> LogoutAsync(HttpContext context)
    {
        // Durum kodu elle yazılıyor: SignOutAsync yanıtı 200 olarak damgalıyor ve sonradan
        // döndürülen NoContent sonucu bunu geri alamıyor. Task<IResult> dönülmesi de
        // uç noktanın OpenAPI şemasına yansımasını sağlar.
        await context.SignOutAsync(SessionAuthenticationDefaults.SchemeName).ConfigureAwait(false);
        context.Response.StatusCode = StatusCodes.Status204NoContent;

        return TypedResults.Empty;
    }

    private static async Task<Results<Ok<CurrentUserResponse>, UnauthorizedHttpResult>> GetMeAsync(
        IAuthService service,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var user = await service.GetAsync(userId, cancellationToken).ConfigureAwait(false);

        // Kullanıcı silinmiş ya da pasife alınmış olabilir; çerez hâlâ geçerli görünse de
        // oturum artık yok sayılır.
        return user is null ? TypedResults.Unauthorized() : TypedResults.Ok(user);
    }

    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordRequest request,
        IAuthService service,
        ClaimsPrincipal principal,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(principal, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        await service.ChangePasswordAsync(userId, request, cancellationToken).ConfigureAwait(false);

        // Parola değişti: mevcut çerez de düşsün, kullanıcı yeni parolayla tekrar girsin.
        // SignOutAsync yanıtı 200 olarak damgaladığı için durum kodu elle yazılıyor;
        // Empty sonucu gövdeye dokunmaz.
        await context.SignOutAsync(SessionAuthenticationDefaults.SchemeName).ConfigureAwait(false);
        context.Response.StatusCode = StatusCodes.Status204NoContent;

        return TypedResults.Empty;
    }

    private static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        userId = Guid.Empty;

        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        return !string.IsNullOrWhiteSpace(raw) && Guid.TryParse(raw, out userId);
    }
}
