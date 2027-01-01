using System.Reflection;
using AiTaskNotifier.Application.Abstractions.Dashboard;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Features.ApiKeys;
using AiTaskNotifier.Application.Features.Auth;
using AiTaskNotifier.Application.Features.Dashboard;
using AiTaskNotifier.Application.Features.Devices;
using AiTaskNotifier.Application.Features.Notifications;
using AiTaskNotifier.Application.Features.TaskRuns;
using AiTaskNotifier.Application.Features.Users;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace AiTaskNotifier.Application;

/// <summary>
/// Application katmanının servis kayıtları.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Kullanım senaryosu servislerini ve doğrulayıcıları kaydeder.
    /// </summary>
    /// <param name="services">Servis koleksiyonu.</param>
    /// <returns>Zincirleme için aynı koleksiyon.</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ITaskRunService, TaskRunService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<ITokenUsageReader, TokenUsageReader>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IApiKeyService, ApiKeyService>();
        services.AddScoped<IDeviceService, DeviceService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<INotificationQueue, NotificationQueue>();

        services.AddSingleton<ITaskNotificationComposer, TaskNotificationComposer>();

        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly(), includeInternalTypes: true);

        return services;
    }
}
