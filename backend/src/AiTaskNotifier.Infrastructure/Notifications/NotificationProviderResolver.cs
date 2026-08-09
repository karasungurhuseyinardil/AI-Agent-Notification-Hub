using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Infrastructure.Notifications;

/// <summary>
/// DI'a kayıtlı tüm sağlayıcıları kanala göre indeksler.
/// Yeni bir sağlayıcı kaydetmek bu sınıfta değişiklik gerektirmez.
/// </summary>
public sealed class NotificationProviderResolver : INotificationProviderResolver
{
    private readonly Dictionary<NotificationChannel, INotificationProvider> _providers;

    /// <summary>Yeni bir <see cref="NotificationProviderResolver"/> oluşturur.</summary>
    /// <param name="providers">DI'a kayıtlı sağlayıcılar.</param>
    public NotificationProviderResolver(IEnumerable<INotificationProvider> providers)
    {
        ArgumentNullException.ThrowIfNull(providers);

        _providers = [];

        // Aynı kanal için birden fazla kayıt varsa sonuncusu kazanır. Bu, testlerde ve
        // özel dağıtımlarda varsayılan sağlayıcıyı DI'da geçersiz kılmayı mümkün kılar.
        // (ToDictionary kullanılamaz: yinelenen anahtarda istisna fırlatır.)
        foreach (var provider in providers)
        {
            _providers[provider.Channel] = provider;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<NotificationChannel> SupportedChannels => [.. _providers.Keys];

    /// <inheritdoc />
    public INotificationProvider? Resolve(NotificationChannel channel) =>
        _providers.TryGetValue(channel, out var provider) ? provider : null;
}
