namespace AiTaskNotifier.Application.Abstractions.Time;

/// <summary>
/// Zamanı soyutlar. Süre hesapları ve zaman aşımı mantığı testte dondurulabilsin diye
/// <c>DateTimeOffset.UtcNow</c> doğrudan çağrılmaz.
/// </summary>
public interface IDateTimeProvider
{
    /// <summary>Şu anki UTC zamanı.</summary>
    DateTimeOffset UtcNow { get; }
}
