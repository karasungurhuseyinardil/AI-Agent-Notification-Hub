namespace AiTaskNotifier.Application.Abstractions.Email;

/// <summary>
/// E-posta gönderimi. Tek kullanıcısı parola sıfırlama akışıdır.
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// Gönderim yapılandırılmış mı. Kapalıysa parola sıfırlama akışı hiç açılmaz.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>E-postayı gönderir.</summary>
    /// <param name="message">Gönderilecek e-posta.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <exception cref="InvalidOperationException">Gönderim yapılandırılmamışsa.</exception>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
