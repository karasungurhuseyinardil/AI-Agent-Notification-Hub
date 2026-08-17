using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Abstractions.Notifications;

/// <summary>
/// Kanaldan bağımsız bildirim taslağı. Kuyruğa alınırken
/// <see cref="Domain.Entities.NotificationRecord"/>'a dönüşür.
/// </summary>
/// <param name="Title">Başlık.</param>
/// <param name="Body">Gövde.</param>
/// <param name="Priority">Öncelik.</param>
/// <param name="Tags">Etiketler.</param>
/// <param name="ClickUrl">Tıklanınca açılacak adres.</param>
/// <param name="Context">
/// Kanala özgü hedef bilgisi: depo adresi, PR numarası, dal, durum. Gönderim arka planda ve
/// çok sonra yapılabildiği için sağlayıcının o an göreve erişimi yok; ihtiyaç duyduğu her
/// şey kayda bu alanla taşınır.
/// </param>
public sealed record NotificationDraft(
    string Title,
    string Body,
    NotificationPriority Priority,
    IReadOnlyList<string> Tags,
    string? ClickUrl = null,
    IReadOnlyDictionary<string, string>? Context = null);
