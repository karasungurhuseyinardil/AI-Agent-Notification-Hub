namespace AiTaskNotifier.Application.Common.Exceptions;

/// <summary>
/// İstek gövdesinin anlamlı olmadığını bildirir. API katmanında HTTP 400'e çevrilir.
/// </summary>
public sealed class BadRequestException : Exception
{
    /// <summary>Yeni bir <see cref="BadRequestException"/> oluşturur.</summary>
    /// <param name="message">Kullanıcıya gösterilecek açıklama.</param>
    public BadRequestException(string message) : base(message)
    {
    }
}
