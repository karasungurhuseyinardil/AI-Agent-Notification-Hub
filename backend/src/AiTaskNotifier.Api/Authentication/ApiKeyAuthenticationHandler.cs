using System.Security.Claims;
using System.Text.Encodings.Web;
using AiTaskNotifier.Application.Features.ApiKeys;
using AiTaskNotifier.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Api.Authentication;

/// <summary>
/// <c>X-Api-Key</c> başlığını doğrular ve anahtarın yetkilerini talep olarak yükler.
/// </summary>
public sealed class ApiKeyAuthenticationHandler : AuthenticationHandler<ApiKeyAuthenticationOptions>
{
    private readonly IApiKeyService _apiKeys;

    /// <summary>Yeni bir <see cref="ApiKeyAuthenticationHandler"/> oluşturur.</summary>
    /// <param name="options">Şema seçenekleri.</param>
    /// <param name="logger">Günlükçü fabrikası.</param>
    /// <param name="encoder">URL kodlayıcı.</param>
    /// <param name="apiKeys">API anahtarı servisi.</param>
    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<ApiKeyAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IApiKeyService apiKeys)
        : base(options, logger, encoder)
    {
        _apiKeys = apiKeys;
    }

    /// <inheritdoc />
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var headerName = Options.HeaderName;

        if (!Request.Headers.TryGetValue(headerName, out var values))
        {
            return AuthenticateResult.NoResult();
        }

        var rawKey = values.ToString();

        if (string.IsNullOrWhiteSpace(rawKey))
        {
            return AuthenticateResult.Fail($"{headerName} başlığı boş.");
        }

        var apiKey = await _apiKeys.AuthenticateAsync(rawKey, Context.RequestAborted).ConfigureAwait(false);

        if (apiKey is null)
        {
            Logger.LogWarning(
                "Geçersiz API anahtarı ile istek: {Path} ({Ip}).",
                Request.Path,
                Context.Connection.RemoteIpAddress);

            return AuthenticateResult.Fail("API anahtarı geçersiz veya süresi dolmuş.");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, apiKey.Id.ToString()),
            new(ClaimTypes.Name, apiKey.Name),
            new(ApiKeyAuthenticationDefaults.ApiKeyIdClaimType, apiKey.Id.ToString()),
        };

        // Anahtarla gelen istek sahibinin verisine yazar. Bu talep yoksa görev sahipsiz
        // açılır ve panelde oturum açan kullanıcı kendi agent'ının görevini göremez.
        if (apiKey.OwnerUserId is { } ownerUserId)
        {
            claims.Add(new Claim(ApiKeyAuthenticationDefaults.UserIdClaimType, ownerUserId.ToString()));
        }

        foreach (var scope in Enum.GetValues<ApiKeyScope>())
        {
            if (scope != ApiKeyScope.None && apiKey.HasScope(scope))
            {
                claims.Add(new Claim(ApiKeyAuthenticationDefaults.ScopeClaimType, scope.ToString()));
            }
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);

        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
