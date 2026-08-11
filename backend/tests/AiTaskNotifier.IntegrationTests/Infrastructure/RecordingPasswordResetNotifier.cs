using System.Collections.Concurrent;
using AiTaskNotifier.Application.Abstractions.Email;

namespace AiTaskNotifier.IntegrationTests.Infrastructure;

/// <summary>
/// Sıfırlama bağlantısını göndermek yerine belleğe yazar.
/// </summary>
/// <remarks>
/// Testlerin belirteci öğrenmesinin başka yolu yok: belirteç veritabanına yalnızca
/// özeti olarak giriyor ve ham değeri sadece e-postada görünüyor.
/// </remarks>
public sealed class RecordingPasswordResetNotifier : IPasswordResetNotifier
{
    private readonly ConcurrentQueue<(string Email, string Token)> _sent = new();

    /// <inheritdoc />
    public bool IsEnabled { get; set; } = true;

    /// <inheritdoc />
    public TimeSpan TokenLifetime { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Gönderilen bağlantı sayısı.</summary>
    public int SentCount => _sent.Count;

    /// <inheritdoc />
    public Task SendAsync(
        string emailAddress,
        string displayName,
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        _sent.Enqueue((emailAddress, rawToken));
        return Task.CompletedTask;
    }

    /// <summary>Verilen adrese gönderilen son belirteci döner.</summary>
    /// <param name="emailAddress">Alıcı adresi.</param>
    /// <exception cref="InvalidOperationException">O adrese hiç gönderim yapılmamışsa.</exception>
    public string LastTokenFor(string emailAddress)
    {
        var token = _sent
            .Where(entry => string.Equals(entry.Email, emailAddress, StringComparison.OrdinalIgnoreCase))
            .Select(entry => entry.Token)
            .LastOrDefault();

        return token ?? throw new InvalidOperationException($"{emailAddress} adresine sıfırlama gönderilmemiş.");
    }
}
