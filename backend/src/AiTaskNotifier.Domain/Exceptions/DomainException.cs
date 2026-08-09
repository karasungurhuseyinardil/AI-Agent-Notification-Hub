namespace AiTaskNotifier.Domain.Exceptions;

/// <summary>
/// Bir iş kuralının ihlal edildiğini bildirir. API katmanında HTTP 409'a çevrilir.
/// </summary>
public class DomainException : Exception
{
    /// <summary>Yeni bir <see cref="DomainException"/> oluşturur.</summary>
    /// <param name="message">Kullanıcıya gösterilebilir hata mesajı.</param>
    public DomainException(string message) : base(message)
    {
    }
}
