using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Contracts.Devices;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Notifications.Fcm;

/// <inheritdoc />
public sealed class PushClientConfigProvider : IPushClientConfigProvider
{
    private readonly FcmCredentials _credentials;
    private readonly FcmClientOptions _client;

    /// <summary>Yeni bir <see cref="PushClientConfigProvider"/> oluşturur.</summary>
    /// <param name="credentials">Servis hesabı.</param>
    /// <param name="options">FCM ayarları.</param>
    public PushClientConfigProvider(FcmCredentials credentials, IOptions<FcmOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _credentials = credentials;
        _client = options.Value.Client;
    }

    /// <inheritdoc />
    public PushClientConfigResponse Get()
    {
        // Yarım yapılandırma kapalı sayılır: uygulama Firebase'e bağlanıp belirteç alır ama
        // sunucu gönderemezse kullanıcı bildirimlerin açık olduğunu sanırdı.
        var enabled = _credentials.IsConfigured
                      && !string.IsNullOrWhiteSpace(_client.AppId)
                      && !string.IsNullOrWhiteSpace(_client.ApiKey)
                      && !string.IsNullOrWhiteSpace(_client.SenderId);

        return enabled
            ? new PushClientConfigResponse(true, _credentials.ProjectId, _client.AppId, _client.ApiKey, _client.SenderId)
            : new PushClientConfigResponse(false);
    }
}
