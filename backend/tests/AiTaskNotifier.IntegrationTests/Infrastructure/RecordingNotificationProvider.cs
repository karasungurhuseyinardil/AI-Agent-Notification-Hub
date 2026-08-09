using System.Collections.Concurrent;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.IntegrationTests.Infrastructure;

/// <summary>
/// Gerçek ntfy yerine geçen sahte sağlayıcı: gönderilen mesajları biriktirir.
/// Testler ağa çıkmaz.
/// </summary>
public sealed class RecordingNotificationProvider : INotificationProvider
{
    private readonly ConcurrentQueue<NotificationMessage> _sent = new();

    /// <inheritdoc />
    public NotificationChannel Channel => NotificationChannel.Ntfy;

    /// <inheritdoc />
    public string DisplayName => "Kayıt eden sahte sağlayıcı";

    /// <summary>Sağlayıcının bir sonraki çağrıda hata döndürmesini sağlar.</summary>
    public bool ShouldFail { get; set; }

    /// <summary>Şimdiye kadar gönderilen mesajlar.</summary>
    public IReadOnlyCollection<NotificationMessage> Sent => _sent;

    /// <inheritdoc />
    public Task<NotificationResult> SendAsync(
        NotificationMessage message,
        CancellationToken cancellationToken = default)
    {
        if (ShouldFail)
        {
            return Task.FromResult(NotificationResult.Permanent("Test hatası"));
        }

        _sent.Enqueue(message);
        return Task.FromResult(NotificationResult.Success("test-message-id"));
    }

    /// <summary>Biriken mesajları temizler.</summary>
    public void Clear() => _sent.Clear();
}
