using System.Threading.RateLimiting;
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

                // Bölümleme anahtarı: API anahtarı varsa o, yoksa IP.
                // Böylece bir agent'ın taşkını diğerlerini etkilemez.
                var partitionKey = context.Request.Headers[options.HeaderName].ToString();

                if (string.IsNullOrWhiteSpace(partitionKey))
                {
                    partitionKey = context.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
                }

                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, options.RateLimitPerMinute),
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = Math.Max(0, options.RateLimitQueueLimit),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });
        });

        return services;
    }
}
