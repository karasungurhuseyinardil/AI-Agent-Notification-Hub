using System.Net;
using AiTaskNotifier.Application.Abstractions.Email;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Email;

/// <summary>
/// Sıfırlama bağlantısını e-posta ile gönderir.
/// </summary>
public sealed class PasswordResetNotifier : IPasswordResetNotifier
{
    private readonly IEmailSender _sender;
    private readonly IOptionsMonitor<EmailOptions> _options;

    /// <summary>Yeni bir <see cref="PasswordResetNotifier"/> oluşturur.</summary>
    /// <param name="sender">E-posta göndericisi.</param>
    /// <param name="options">E-posta ayarları.</param>
    public PasswordResetNotifier(IEmailSender sender, IOptionsMonitor<EmailOptions> options)
    {
        _sender = sender;
        _options = options;
    }

    /// <inheritdoc />
    public bool IsEnabled => _sender.IsConfigured;

    /// <inheritdoc />
    public TimeSpan TokenLifetime =>
        TimeSpan.FromMinutes(Math.Max(5, _options.CurrentValue.ResetTokenLifetimeMinutes));

    /// <inheritdoc />
    public Task SendAsync(
        string emailAddress,
        string displayName,
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        var settings = _options.CurrentValue;
        var baseUrl = (settings.AppBaseUrl ?? string.Empty).TrimEnd('/');

        // Belirteç sorgu dizesine giriyor; Base64Url olduğu için kaçış gerektiren karakter
        // taşımaz ama kodlamayı yine de atlamıyoruz.
        var link = $"{baseUrl}/reset-password?token={Uri.EscapeDataString(rawToken)}";
        var minutes = (int)TokenLifetime.TotalMinutes;

        var text =
            $"""
             Merhaba {displayName},

             AI Task Notifier hesabınız için parola sıfırlama isteği alındı.
             Yeni parolanızı belirlemek için bu adresi açın:

             {link}

             Bağlantı {minutes} dakika geçerlidir ve yalnızca bir kez kullanılabilir.

             Bu isteği siz yapmadıysanız hiçbir şey yapmanıza gerek yok; parolanız değişmez.
             """;

        var safeName = WebUtility.HtmlEncode(displayName);
        var safeLink = WebUtility.HtmlEncode(link);

        var html =
            $"""
             <p>Merhaba {safeName},</p>
             <p>AI Task Notifier hesabınız için parola sıfırlama isteği alındı.</p>
             <p><a href="{safeLink}">Yeni parolamı belirle</a></p>
             <p>Bağlantı {minutes} dakika geçerlidir ve yalnızca bir kez kullanılabilir.</p>
             <p>Bu isteği siz yapmadıysanız hiçbir şey yapmanıza gerek yok; parolanız değişmez.</p>
             """;

        return _sender.SendAsync(
            new EmailMessage(emailAddress, "AI Task Notifier — parola sıfırlama", text, html),
            cancellationToken);
    }
}
