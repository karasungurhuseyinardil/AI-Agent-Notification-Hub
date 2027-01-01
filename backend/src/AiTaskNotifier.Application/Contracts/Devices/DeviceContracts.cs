namespace AiTaskNotifier.Application.Contracts.Devices;

/// <summary>Telefonu bildirim almak üzere kaydetme isteği.</summary>
/// <param name="Token">Firebase kurulum kimliği (FID).</param>
/// <param name="Name">Panelde görünecek cihaz adı.</param>
/// <param name="Platform">Platform (<c>android</c> / <c>ios</c>).</param>
public sealed record RegisterDeviceRequest(string Token, string Name, string? Platform = null);

/// <summary>Kayıtlı cihaz.</summary>
/// <param name="Id">Cihazın kanal kimliği.</param>
/// <param name="Name">Cihaz adı.</param>
/// <param name="IsEnabled">Bildirim alıyor mu.</param>
public sealed record DeviceResponse(Guid Id, string Name, bool IsEnabled);

/// <summary>Mobil uygulamanın Firebase istemci ayarları.</summary>
/// <param name="Enabled">Sunucu anlık bildirim gönderebiliyor mu.</param>
/// <param name="ProjectId">Firebase proje kimliği.</param>
/// <param name="AppId">Android uygulama kimliği.</param>
/// <param name="ApiKey">İstemci API anahtarı.</param>
/// <param name="SenderId">Gönderen kimliği.</param>
public sealed record PushClientConfigResponse(
    bool Enabled,
    string? ProjectId = null,
    string? AppId = null,
    string? ApiKey = null,
    string? SenderId = null);
