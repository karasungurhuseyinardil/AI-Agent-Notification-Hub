using AiTaskNotifier.Api.Authentication;
using AiTaskNotifier.Domain.Enums;
using Microsoft.AspNetCore.Authorization;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Yetki politikalarının adları ve kayıtları.
/// </summary>
public static class AuthorizationPolicies
{
    /// <summary>Görev ve istatistik okuma.</summary>
    public const string TaskRead = nameof(ApiKeyScope.TaskRead);

    /// <summary>Görev oluşturma ve güncelleme.</summary>
    public const string TaskWrite = nameof(ApiKeyScope.TaskWrite);

    /// <summary>Bildirim gönderme ve sağlayıcı testi.</summary>
    public const string NotificationSend = nameof(ApiKeyScope.NotificationSend);

    /// <summary>Anahtar ve kanal yönetimi.</summary>
    public const string Admin = nameof(ApiKeyScope.Admin);

    /// <summary>Politikaları kaydeder.</summary>
    /// <param name="services">Servis koleksiyonu.</param>
    public static IServiceCollection AddApiAuthorization(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddAuthorizationBuilder()
            .AddPolicy(TaskRead, policy => RequireScope(policy, ApiKeyScope.TaskRead))
            .AddPolicy(TaskWrite, policy => RequireScope(policy, ApiKeyScope.TaskWrite))
            .AddPolicy(NotificationSend, policy => RequireScope(policy, ApiKeyScope.NotificationSend))
            .AddPolicy(Admin, policy => RequireScope(policy, ApiKeyScope.Admin));

        return services;
    }

    /// <summary>
    /// Anahtarın ilgili yetkiye sahip olmasını şart koşar.
    /// <see cref="ApiKeyScope.Admin"/> talebi doğrulama sırasında zaten tüm yetkileri kapsar.
    /// </summary>
    private static void RequireScope(AuthorizationPolicyBuilder policy, ApiKeyScope scope) =>
        policy
            .AddAuthenticationSchemes(ApiKeyAuthenticationDefaults.SchemeName)
            .RequireAuthenticatedUser()
            .RequireClaim(ApiKeyAuthenticationDefaults.ScopeClaimType, scope.ToString());
}
