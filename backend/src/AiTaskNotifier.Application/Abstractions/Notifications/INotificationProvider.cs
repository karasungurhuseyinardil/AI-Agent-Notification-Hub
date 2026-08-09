using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>
/// Bir bildirim kanalının gönderim sözleşmesi.
/// <para>
/// Yeni kanal eklemek için: bu arayüzü uygulayan bir sınıf yaz,
/// <c>services.AddSingleton&lt;INotificationProvider, XProvider&gt;()</c> ile kaydet. Başka
/// hiçbir yeri değiştirmen gerekmez — çözümleyici ve dispatcher kanalı kendi bulur.
/// </para>
/// </summary>
public interface INotificationProvider
{
    /// <summary>Sağlayıcının sorumlu olduğu kanal.</summary>
    NotificationChannel Channel { get; }

    /// <summary>Kanalın insan tarafından okunabilir adı.</summary>
    string DisplayName { get; }

    /// <summary>Mesajı kanala gönderir.</summary>
    /// <param name="message">Gönderilecek mesaj.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Gönderim sonucu. Sağlayıcı istisna fırlatmaz, sonuç döner.</returns>
    Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gönderilmiş bir bildirimi kanaldan geri çeker; destekleniyorsa abone cihazlardaki
    /// kopyası da düşer.
    /// <para>
    /// Varsayılan uygulama <see langword="false"/> döner: geri çekmeyi desteklemeyen
    /// kanallar (çoğu e-posta/webhook hedefi) bu üyeyi yok sayabilir. Sağlayıcı istisna
    /// fırlatmaz; başarısızlık <see langword="false"/> ile bildirilir, çünkü görev silme
    /// akışı bu yüzden durmamalı.
    /// </para>
    /// </summary>
    /// <param name="providerMessageId">Gönderimde dönen sağlayıcı referansı.</param>
    /// <param name="settingsJson">Kanala özgü ayarlar (JSON).</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Geri çekme başarılıysa <see langword="true"/>.</returns>
    Task<bool> RevokeAsync(
        string providerMessageId,
        string settingsJson,
        CancellationToken cancellationToken = default) => Task.FromResult(false);
}
