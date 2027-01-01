namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>
/// Bir gönderim denemesinin sonucu. <see cref="IsRetryable"/> dispatcher'ın
/// yeniden deneyip denemeyeceğini belirler; yapılandırma hatası tekrar denenmez.
/// </summary>
/// <param name="IsSuccess">Sağlayıcı mesajı kabul etti mi.</param>
/// <param name="ProviderMessageId">Sağlayıcının döndürdüğü referans.</param>
/// <param name="Error">Hata açıklaması.</param>
/// <param name="IsRetryable">Hata geçici mi.</param>
/// <param name="IsTargetGone">Hedef kalıcı olarak yok mu; öyleyse kanal kapatılır.</param>
public sealed record NotificationResult(
    bool IsSuccess,
    string? ProviderMessageId = null,
    string? Error = null,
    bool IsRetryable = false,
    bool IsTargetGone = false)
{
    /// <summary>Başarılı sonuç üretir.</summary>
    /// <param name="providerMessageId">Sağlayıcı referansı.</param>
    public static NotificationResult Success(string? providerMessageId = null) =>
        new(true, providerMessageId);

    /// <summary>Yeniden denenebilir hata üretir (ağ hatası, 5xx, 429).</summary>
    /// <param name="error">Hata açıklaması.</param>
    public static NotificationResult Transient(string error) =>
        new(false, null, error, IsRetryable: true);

    /// <summary>Yeniden denenmeyecek hata üretir (yanlış yapılandırma, 4xx).</summary>
    /// <param name="error">Hata açıklaması.</param>
    public static NotificationResult Permanent(string error) =>
        new(false, null, error, IsRetryable: false);

    /// <summary>
    /// Hedef kalıcı olarak yok (ör. uygulama telefondan kaldırıldı). Dağıtıcı kanalı kapatır.
    /// </summary>
    /// <param name="error">Hata açıklaması.</param>
    public static NotificationResult Gone(string error) =>
        new(false, null, error, IsRetryable: false, IsTargetGone: true);
}
