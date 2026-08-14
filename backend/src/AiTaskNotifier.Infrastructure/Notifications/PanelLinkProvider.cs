using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Infrastructure.Email;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Notifications;

/// <summary>
/// <see cref="IPanelLinkProvider"/> uygulaması. Adresi <c>Panel:BaseUrl</c>, o boşsa
/// <c>Email:AppBaseUrl</c> verir.
/// </summary>
public sealed class PanelLinkProvider : IPanelLinkProvider
{
    private readonly IOptionsMonitor<PanelOptions> _panel;
    private readonly IOptionsMonitor<EmailOptions> _email;

    /// <summary>Yeni bir <see cref="PanelLinkProvider"/> oluşturur.</summary>
    /// <param name="panel">Panel ayarları.</param>
    /// <param name="email">E-posta ayarları; panel adresi boşsa oradaki adres kullanılır.</param>
    public PanelLinkProvider(IOptionsMonitor<PanelOptions> panel, IOptionsMonitor<EmailOptions> email)
    {
        _panel = panel;
        _email = email;
    }

    /// <inheritdoc />
    public string? TaskUrl(Guid taskRunId)
    {
        var baseUrl = Resolve();

        if (baseUrl is null || taskRunId == Guid.Empty)
        {
            return null;
        }

        // Panelin istemci yönlendiricisi gerçek yol kullanıyor: /tasks/<id> yenilendiğinde
        // sunucuya düşer ve index.html'e geri döner (Program.cs'teki fallback).
        return $"{baseUrl}/tasks/{taskRunId}";
    }

    /// <summary>Yapılandırılmış adresi doğrular; geçersiz değer bağlantı üretmez.</summary>
    private string? Resolve()
    {
        var configured = FirstNonEmpty(_panel.CurrentValue.BaseUrl, _email.CurrentValue.AppBaseUrl);

        if (configured is null)
        {
            return null;
        }

        // Şema zorunlu: "ad.onrender.com" gibi bir değer ntfy'de tıklanabilir bağlantıya
        // dönüşmez, sessizce işe yaramayan bir bildirim üretirdi.
        return Uri.TryCreate(configured, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? configured.TrimEnd('/')
            : null;
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();
}
