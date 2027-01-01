using AiTaskNotifier.Application.Contracts.Devices;

namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>Mobil uygulamanın anlık bildirim servisine bağlanması için gereken ayarları verir.</summary>
public interface IPushClientConfigProvider
{
    /// <summary>İstemci ayarlarını döner; sunucuda yapılandırılmamışsa kapalı döner.</summary>
    PushClientConfigResponse Get();
}
