using AiTaskNotifier.Application.Abstractions.Security;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Security;

/// <summary>
/// Kayıt ayarını yapılandırmadan okur.
/// </summary>
public sealed class RegistrationGate : IRegistrationGate
{
    private readonly IOptionsMonitor<SecurityOptions> _options;

    /// <summary>Yeni bir <see cref="RegistrationGate"/> oluşturur.</summary>
    /// <param name="options">
    /// Güvenlik ayarları. İzleyici (monitor) kullanılıyor: ayar yeniden yüklenebilen bir
    /// kaynaktan gelirse değişiklik yeniden başlatmadan geçerli olsun.
    /// </param>
    public RegistrationGate(IOptionsMonitor<SecurityOptions> options) => _options = options;

    /// <inheritdoc />
    public bool IsEnabled => _options.CurrentValue.AllowRegistration;
}
