using System.Security.Claims;
using AiTaskNotifier.Api.Authentication;
using AiTaskNotifier.Application.Features.Auth;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Api.Filters;

/// <summary>
/// Yalnızca yönetici rolündeki panel kullanıcılarının geçmesine izin verir.
/// </summary>
/// <remarks>
/// Rol talebi (claim) oturum çerezine giriş anında yazılır ve çerez 14 gün yaşar.
/// Yetkiyi yalnızca talebe bakarak vermek, rolü elinden alınmış bir kullanıcının
/// oturumu düşene kadar yönetici kalması demek olurdu; bu yüzden rol her istekte
/// veritabanından okunur.
/// </remarks>
public sealed class AdminOnlyFilter : IEndpointFilter
{
    private readonly IAuthService _auth;

    /// <summary>Yeni bir <see cref="AdminOnlyFilter"/> oluşturur.</summary>
    /// <param name="auth">Oturum servisi; güncel rolü verir.</param>
    public AdminOnlyFilter(IAuthService auth) => _auth = auth;

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var raw = context.HttpContext.User.FindFirstValue(ApiKeyAuthenticationDefaults.UserIdClaimType);

        if (!Guid.TryParse(raw, out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var user = await _auth
            .GetAsync(userId, context.HttpContext.RequestAborted)
            .ConfigureAwait(false);

        if (user is null)
        {
            return TypedResults.Unauthorized();
        }

        return user.Role == UserRole.Admin
            ? await next(context).ConfigureAwait(false)
            : TypedResults.Forbid();
    }
}
