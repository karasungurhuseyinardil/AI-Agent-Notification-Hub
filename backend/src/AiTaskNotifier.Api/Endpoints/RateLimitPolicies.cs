using System.Security.Claims;
using System.Threading.RateLimiting;
using AiTaskNotifier.Api.Authentication;
using AiTaskNotifier.Infrastructure.Security;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Hız sınırı politikaları.
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>API anahtarı başına sabit pencere sınırı.</summary>
    public const string PerApiKey = "per-api-key";

    /// <summary>
    /// Giriş denemeleri için IP başına dar pencere. Hesap kilidi asıl savunmadır ama
    /// kilit hesap adı bilindiğinde işler; bu sınır, farklı e-postalarla sırayla deneyen
    /// bir saldırganı da yavaşlatır.
    /// </summary>
    public const string Login = "login";

    /// <summary>Bir IP'nin dakikada yapabileceği giriş denemesi.</summary>
    private const int LoginAttemptsPerMinute = 10;

    /// <summary>Hız sınırlayıcıyı kaydeder.</summary>
    /// <param name="services">Servis koleksiyonu.</param>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            limiter.AddPolicy(PerApiKey, context =>
            {
                var options = context.RequestServices
                    .GetRequiredService<IOptions<SecurityOptions>>().Value;

                // Yalnızca doğrulanmış kimlik (anahtar ya da oturum) üzerinden bölünür.
                // Doğrulanmamış X-Api-Key başlığını anahtar yapmak, rastgele başlık gönderen
                // saldırgana hem sınırı atlatma hem sınırsız kova ayırıp belleği tüketme yolu açardı.
                string? partitionKey = null;

                if (context.User.Identity?.IsAuthenticated == true)
                {
                    var keyId = context.User.FindFirstValue(ApiKeyAuthenticationDefaults.ApiKeyIdClaimType);

                    if (!string.IsNullOrWhiteSpace(keyId))
                    {
                        partitionKey = $"key:{keyId}";
                    }
                    else
                    {
                        var userId = context.User.FindFirstValue(ApiKeyAuthenticationDefaults.UserIdClaimType)
                                     ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);

                        if (!string.IsNullOrWhiteSpace(userId))
                        {
                            partitionKey = $"user:{userId}";
                        }
                    }
                }

                partitionKey ??= $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "anonymous"}";

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, options.RateLimitPerMinute),
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = Math.Max(0, options.RateLimitQueueLimit),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            limiter.AddPolicy(Login, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = LoginAttemptsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });

        return services;
    }
}
