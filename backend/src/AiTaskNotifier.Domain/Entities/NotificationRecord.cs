using AiTaskNotifier.Domain.Common;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// Outbox kaydı. İstek yolunda oluşturulur, arka plan dispatcher'ı tarafından gönderilir.
/// Uygulama yeniden başlasa da kayıt kaybolmaz.
/// </summary>
public sealed class NotificationRecord : BaseEntity, IAuditableEntity, IOwnedEntity
{
    /// <summary>
    /// Kaydın sahibi. Bildirim geçmişi ekranı görev başlığını gösterdiği için sahiplik
    /// burada da gerekli; kaydı üreten görevin ya da kanalın sahibiyle aynıdır.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>Bildirimi tetikleyen görev (varsa).</summary>
    public Guid? TaskRunId { get; set; }

    /// <summary>Bildirimi tetikleyen görev.</summary>
    public TaskRun? TaskRun { get; set; }

    /// <summary>Gönderim kanalı.</summary>
    public NotificationChannel Channel { get; set; }

    /// <summary>
    /// Gönderimde kullanılacak kanal yapılandırması. Aynı kanaldan birden fazla hedef
    /// tanımlanabildiği için (ör. iki ayrı ntfy topic'i) kayıt hangi yapılandırmaya ait olduğunu taşır.
    /// </summary>
    public Guid? ChannelConfigId { get; set; }

    /// <summary>Gönderimde kullanılacak kanal yapılandırması.</summary>
    public NotificationChannelConfig? ChannelConfig { get; set; }

    /// <summary>Bildirim başlığı.</summary>
    public required string Title { get; set; }

    /// <summary>Bildirim gövdesi.</summary>
    public required string Body { get; set; }

    /// <summary>Öncelik.</summary>
    public NotificationPriority Priority { get; set; } = NotificationPriority.Default;

    /// <summary>Virgülle ayrılmış etiketler (ntfy emoji kısayolları dâhil).</summary>
    public string? Tags { get; set; }

    /// <summary>Bildirime tıklandığında açılacak adres.</summary>
    public string? ClickUrl { get; set; }

    /// <summary>
    /// Kanala özgü hedef bilgisi (JSON). Kaydı üreten görevden taşınır: depo adresi, PR
    /// numarası, dal ve durum gibi alanlar burada durur.
    /// </summary>
    /// <remarks>
    /// Ayrı bir alan gerekiyordu çünkü gönderim, kaydı üreten istekten saatler sonra ve
    /// arka planda yapılabiliyor; sağlayıcının o an göreve erişimi yok. Bilgi kaydın
    /// kendisinde durmazsa "hangi PR'a yorum yazılacak" sorusu gönderim anında
    /// yanıtlanamaz.
    /// </remarks>
    public string? ContextJson { get; set; }

    /// <summary>Teslim durumu.</summary>
    public NotificationDeliveryStatus Status { get; set; } = NotificationDeliveryStatus.Pending;

    /// <summary>Yapılan gönderim denemesi sayısı.</summary>
    public int AttemptCount { get; set; }

    /// <summary>Bir sonraki denemenin en erken zamanı (üstel geri çekilme).</summary>
    public DateTimeOffset? NextAttemptAt { get; set; }

    /// <summary>Başarılı gönderim anı.</summary>
    public DateTimeOffset? SentAt { get; set; }

    /// <summary>Son denemedeki hata mesajı.</summary>
    public string? LastError { get; set; }

    /// <summary>Sağlayıcının döndürdüğü referans (ör. ntfy mesaj kimliği).</summary>
    public string? ProviderMessageId { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAt { get; set; }
}
