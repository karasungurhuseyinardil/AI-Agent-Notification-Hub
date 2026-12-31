using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Features.Auth;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Api.Filters;

/// <summary>
/// Sistem genelini etkileyen uç noktaları (ör. tam veritabanı yedeği) yalnızca yönetici
/// rolüne ya da kullanıcısız kurulumdaki yönetici anahtarına açar.
/// </summary>
/// <remarks>
/// Panel oturumları ve üye hesaplarının ürettiği API anahtarları, kullanıcıların kendi
/// kanallarını ve anahtarlarını yönetebilmesi için <see cref="ApiKeyScope.Admin"/> kapsamı
/// taşıyabilir. Tüm veritabanını dışarı veren uç noktalarda bu kapsam tek başına yeterli
/// değildir: istek bir kullanıcıya bağlıysa o kullanıcının aktif bir
/// <see cref="UserRole.Admin"/> olması şarttır.
/// </remarks>
public sealed class SystemAdminFilter : IEndpointFilter
{
    private readonly ICurrentActor _actor;
    private readonly IAuthService _auth;

    /// <summary>Yeni bir <see cref="SystemAdminFilter"/> oluşturur.</summary>
    /// <param name="actor">İsteği yapan kimlik.</param>
    /// <param name="auth">Güncel kullanıcı bilgisini okuyan servis.</param>
    public SystemAdminFilter(ICurrentActor actor, IAuthService auth)
    {
        _actor = actor;
        _auth = auth;
    }

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        // Kullanıcısız (tek kişilik/yerel) kurulumda sahip yoktur; uç noktanın
        // AuthorizationPolicies.Admin kontrolü bu durumda yeterlidir.
        if (_actor.UserId is not { } userId)
        {
            return await next(context).ConfigureAwait(false);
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
