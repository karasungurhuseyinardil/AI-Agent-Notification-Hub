using AiTaskNotifier.Application.Abstractions.Email;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace AiTaskNotifier.Infrastructure.Email;

/// <summary>
/// <see cref="IEmailSender"/> uygulaması. Her gönderimde yeni bağlantı açar.
/// </summary>
/// <remarks>
/// Bağlantı havuzu tutulmuyor: gönderim yalnızca parola sıfırlamada, yani günde birkaç
/// kez oluyor. Açık bir SMTP bağlantısını saatlerce beklemede tutmak, kazandırdığı
/// milisaniyeden çok daha fazla sorun çıkarırdı.
/// </remarks>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IOptionsMonitor<EmailOptions> _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    /// <summary>Yeni bir <see cref="SmtpEmailSender"/> oluşturur.</summary>
    /// <param name="options">SMTP ayarları.</param>
    /// <param name="logger">Günlükçü.</param>
    public SmtpEmailSender(IOptionsMonitor<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsConfigured => _options.CurrentValue.IsConfigured;

    /// <inheritdoc />
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var settings = _options.CurrentValue;

        if (!settings.IsConfigured)
        {
            throw new InvalidOperationException(
                "E-posta gönderimi yapılandırılmamış. Email:Host, Email:FromAddress ve Email:AppBaseUrl gerekli.");
        }

        // IsConfigured ikisinin de dolu olduğunu garanti ediyor ama derleyici bunu
        // göremiyor; yerel değişkenler hem null uyarısını kaldırıyor hem de ayarın
        // gönderim ortasında değişmesini engelliyor (IOptionsMonitor canlı okur).
        var host = settings.Host!;
        var fromAddress = settings.FromAddress!;

        var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(settings.FromName, fromAddress));
        mail.To.Add(MailboxAddress.Parse(message.ToAddress));
        mail.Subject = message.Subject;

        var builder = new BodyBuilder { TextBody = message.TextBody };

        if (!string.IsNullOrWhiteSpace(message.HtmlBody))
        {
            builder.HtmlBody = message.HtmlBody;
        }

        mail.Body = builder.ToMessageBody();

        // Zaman aşımı açıkça veriliyor: varsayılan iki dakika ve gönderim kullanıcının
        // isteği içinde yapılıyor. Giden SMTP portu kapalı bir ağda (birçok yönetilen
        // barındırma platformu bunu yapıyor) bağlantı reddedilmiyor, yanıtsız kalıyor;
        // varsayılanla panel dakikalarca "gönderiliyor" durumunda asılı kalırdı.
        using var client = new SmtpClient
        {
            Timeout = Math.Max(5, settings.TimeoutSeconds) * 1000,
        };

        // 465 örtük TLS ister; diğer portlarda STARTTLS ile şifreli kanala geçilir.
        var secureOption = settings.Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

        await client.ConnectAsync(host, settings.Port, secureOption, cancellationToken)
            .ConfigureAwait(false);

        // Kimlik doğrulaması istemeyen (ör. yerel relay) sunucular da var.
        if (!string.IsNullOrWhiteSpace(settings.UserName))
        {
            await client.AuthenticateAsync(settings.UserName, settings.Password ?? string.Empty, cancellationToken)
                .ConfigureAwait(false);
        }

        await client.SendAsync(mail, cancellationToken).ConfigureAwait(false);
        await client.DisconnectAsync(quit: true, cancellationToken).ConfigureAwait(false);

        // Konu ve alıcı günlüğe girer, gövde girmez: sıfırlama belirteci gövdededir.
        _logger.LogInformation("E-posta gönderildi: {Subject} -> {Recipient}", message.Subject, message.ToAddress);
    }
}
