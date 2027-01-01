using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>
/// Bir sağlayıcıya teslim edilmeye hazır bildirim. Kanala özgü ayarlar
/// <see cref="SettingsJson"/> içinde taşınır; sağlayıcı kendi ayar tipine çözer.
/// </summary>
/// <param name="NotificationId">Outbox kaydının kimliği (izlenebilirlik için).</param>
/// <param name="Channel">Hedef kanal.</param>
/// <param name="Title">Başlık.</param>
/// <param name="Body">Gövde.</param>
/// <param name="Priority">Öncelik.</param>
/// <param name="Tags">Etiketler (ntfy emoji kısayolları dâhil).</param>
/// <param name="ClickUrl">Tıklanınca açılacak adres.</param>
/// <param name="SettingsJson">Kanala özgü ayarlar (JSON).</param>
/// <param name="Context">
/// Kaydı üreten görevden taşınan hedef bilgisi (depo, PR numarası, dal, durum). Yorum
/// kanalları hedefi buradan çözer.
/// </param>
/// <param name="TaskRunId">İlgili görev; mobil uygulama dokununca bu görevi açar.</param>
public sealed record NotificationMessage(
    Guid NotificationId,
    NotificationChannel Channel,
    string Title,
    string Body,
    NotificationPriority Priority,
    IReadOnlyList<string> Tags,
    string? ClickUrl,
    string SettingsJson,
    IReadOnlyDictionary<string, string>? Context = null,
    Guid? TaskRunId = null);
