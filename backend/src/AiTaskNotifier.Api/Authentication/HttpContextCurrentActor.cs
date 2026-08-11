using System.Security.Claims;
using AiTaskNotifier.Application.Abstractions.Security;

namespace AiTaskNotifier.Api.Authentication;

/// <summary>
/// Denetim kaydı için gereken çağıran bilgilerini <c>HttpContext</c>'ten okur.
/// </summary>
public sealed class HttpContextCurrentActor : ICurrentActor
{
    private readonly IHttpContextAccessor _accessor;

    /// <summary>Yeni bir <see cref="HttpContextCurrentActor"/> oluşturur.</summary>
    /// <param name="accessor">HTTP bağlam erişimcisi.</param>
    public HttpContextCurrentActor(IHttpContextAccessor accessor) => _accessor = accessor;

    /// <inheritdoc />
    public Guid? UserId => ReadGuidClaim(ApiKeyAuthenticationDefaults.UserIdClaimType);

    /// <inheritdoc />
    public Guid? ApiKeyId => ReadGuidClaim(ApiKeyAuthenticationDefaults.ApiKeyIdClaimType);

    /// <inheritdoc />
    public string? ApiKeyName => _accessor.HttpContext?.User.FindFirstValue(ClaimTypes.Name);

    /// <inheritdoc />
    public string? IpAddress => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    private Guid? ReadGuidClaim(string claimType)
    {
        var value = _accessor.HttpContext?.User.FindFirstValue(claimType);
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
