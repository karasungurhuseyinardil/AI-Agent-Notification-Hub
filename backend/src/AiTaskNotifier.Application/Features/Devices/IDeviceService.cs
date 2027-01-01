using AiTaskNotifier.Application.Contracts.Devices;
using AiTaskNotifier.Application.Contracts.Notifications;

namespace AiTaskNotifier.Application.Features.Devices;

/// <summary>Mobil uygulamanın kurulu olduğu cihazları yönetir.</summary>
public interface IDeviceService
{
    /// <summary>Cihazı isteği yapan kullanıcıya kaydeder; zaten kayıtlıysa tazeler.</summary>
    /// <param name="request">Cihaz bilgisi.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<DeviceResponse> RegisterAsync(RegisterDeviceRequest request, CancellationToken cancellationToken = default);

    /// <summary>Cihazın kaydını siler; bir daha bildirim almaz.</summary>
    /// <param name="id">Cihaz kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task UnregisterAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Yalnızca bu cihaza deneme bildirimi gönderir.</summary>
    /// <param name="id">Cihaz kimliği.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TestProviderResponse> TestAsync(Guid id, CancellationToken cancellationToken = default);
}
