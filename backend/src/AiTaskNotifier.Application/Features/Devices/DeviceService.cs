using System.Diagnostics;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Security;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Common.Exceptions;
using AiTaskNotifier.Application.Contracts.Devices;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Features.Devices;

/// <summary>
/// Cihaz kaydının uygulaması. Cihaz ayrı bir tablo değil, <see cref="NotificationChannel.MobileApp"/>
/// türünde bir bildirim kanalıdır: öncelik eşiği, tetikleyici durumlar, duraklatma ve gönderim
/// geçmişi böylece telefonlar için de panelden yönetilir.
/// </summary>
public sealed class DeviceService : IDeviceService
{
    private readonly INotificationChannelConfigRepository _channels;
    private readonly INotificationProviderResolver _providers;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditRecorder _audit;
    private readonly ICurrentActor _actor;

    /// <summary>Yeni bir <see cref="DeviceService"/> oluşturur.</summary>
    /// <param name="channels">Kanal deposu.</param>
    /// <param name="providers">Sağlayıcı çözümleyici.</param>
    /// <param name="unitOfWork">İş birimi.</param>
    /// <param name="audit">Denetim kaydedici.</param>
    /// <param name="actor">İsteği yapan taraf.</param>
    public DeviceService(
        INotificationChannelConfigRepository channels,
        INotificationProviderResolver providers,
        IUnitOfWork unitOfWork,
        IAuditRecorder audit,
        ICurrentActor actor)
    {
        _channels = channels;
        _providers = providers;
        _unitOfWork = unitOfWork;
        _audit = audit;
        _actor = actor;
    }

    /// <inheritdoc />
    public async Task<DeviceResponse> RegisterAsync(
        RegisterDeviceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var token = request.Token.Trim();
        var sameDevice = (await _channels.ListDevicesForAllOwnersAsync(cancellationToken).ConfigureAwait(false))
            .Where(config => ReadToken(config) == token)
            .ToList();

        var device = sameDevice.FirstOrDefault(config => config.OwnerUserId == _actor.UserId);

        // Telefon el değiştirmiş ya da başka hesapla girilmiş olabilir. Eski sahibin kaydı
        // kalsaydı onun görev bildirimleri bu telefona düşmeye devam ederdi.
        foreach (var stale in sameDevice.Where(config => config != device))
        {
            _channels.Remove(stale);
        }

        if (device is null)
        {
            device = new NotificationChannelConfig
            {
                OwnerUserId = _actor.UserId,
                Channel = NotificationChannel.MobileApp,
                Name = request.Name.Trim(),
                SettingsJson = JsonDictionary.Serialize(new Dictionary<string, string>
                {
                    [DeviceSettings.Token] = token,
                    [DeviceSettings.Platform] = request.Platform ?? "android",
                })!,
            };

            await _channels.AddAsync(device, cancellationToken).ConfigureAwait(false);

            await _audit
                .RecordAsync("Device.Register", nameof(NotificationChannelConfig), device.Id, device.Name, cancellationToken)
                .ConfigureAwait(false);
        }

        // Var olan kayıtta ad ve etkinlik değiştirilmez: uygulama her açılışta yeniden
        // kaydoluyor ve kullanıcının panelde verdiği adı ya da duraklatmayı geri alırdı.
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new DeviceResponse(device.Id, device.Name, device.IsEnabled);
    }

    /// <inheritdoc />
    public async Task UnregisterAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var device = await LoadAsync(id, cancellationToken).ConfigureAwait(false);

        _channels.Remove(device);

        await _audit
            .RecordAsync("Device.Unregister", nameof(NotificationChannelConfig), id, device.Name, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TestProviderResponse> TestAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var device = await LoadAsync(id, cancellationToken).ConfigureAwait(false);

        if (!device.IsEnabled)
        {
            throw new BadRequestException("Bu cihazın bildirimleri duraklatılmış.");
        }

        var provider = _providers.Resolve(NotificationChannel.MobileApp)
                       ?? throw new BadRequestException("Mobil bildirim sağlayıcısı kayıtlı değil.");

        var stopwatch = Stopwatch.StartNew();

        var result = await provider
            .SendAsync(
                new NotificationMessage(
                    Guid.NewGuid(),
                    NotificationChannel.MobileApp,
                    "🔔 AI Task Notifier",
                    "Deneme bildirimi. Bunu görüyorsan telefon hazır.",
                    NotificationPriority.Default,
                    [],
                    null,
                    device.SettingsJson),
                cancellationToken)
            .ConfigureAwait(false);

        return new TestProviderResponse(
            NotificationChannel.MobileApp,
            result.IsSuccess,
            result.Error,
            stopwatch.ElapsedMilliseconds);
    }

    private async Task<NotificationChannelConfig> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        // GetByIdAsync sahiplik filtresinden geçer: başkasının cihazı burada bulunamaz.
        var config = await _channels.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);

        return config is { Channel: NotificationChannel.MobileApp }
            ? config
            : throw new NotFoundException("Cihaz", id);
    }

    private static string? ReadToken(NotificationChannelConfig config) =>
        JsonDictionary.Deserialize(config.SettingsJson).GetValueOrDefault(DeviceSettings.Token);
}
