using AiTaskNotifier.Domain.Common;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// Bir bildirim kanalının yapılandırması. Kanala özgü ayarlar <see cref="SettingsJson"/>
/// içinde tutulur; böylece yeni kanal eklemek şema değişikliği gerektirmez.
/// </summary>
public sealed class NotificationChannelConfig : BaseEntity, IAuditableEntity, IOwnedEntity
{
    /// <summary>
    /// Kanalın sahibi. Bildirim metni görev başlığını taşıdığı için kanal sahipliği
    /// veri sahipliği kadar kritiktir: sahipsiz bırakılırsa bir kullanıcının görev
    /// başlıkları başka kullanıcının telefonuna düşer.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    /// <summary>Yapılandırmanın hedeflediği kanal.</summary>
    public NotificationChannel Channel { get; set; }

    /// <summary>Kullanıcının verdiği ad (ör. "Telefon - ntfy").</summary>
    public required string Name { get; set; }

    /// <summary>Kanal etkin mi.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Kanala özgü ayarlar (JSON).</summary>
    public string SettingsJson { get; set; } = "{}";

    /// <summary>
    /// Bildirimin tetikleneceği durumlar; virgülle ayrılmış <see cref="TaskRunStatus"/> adları.
    /// Boşsa varsayılan kural (yalnızca terminal durumlar) uygulanır.
    /// </summary>
    public string? TriggerStatuses { get; set; }

    /// <summary>Bu eşiğin altındaki öncelikli bildirimler bu kanala gönderilmez.</summary>
    public NotificationPriority MinimumPriority { get; set; } = NotificationPriority.Min;

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAt { get; set; }
}
