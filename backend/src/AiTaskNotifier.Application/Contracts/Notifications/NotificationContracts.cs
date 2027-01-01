using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.Notifications;

/// <summary>Bildirim kuyruğunun anlık sağlığı.</summary>
/// <param name="Pending">Gönderilmeyi bekleyen kayıt sayısı.</param>
/// <param name="Sent">Başarıyla gönderilmiş kayıt sayısı.</param>
/// <param name="Failed">Tüm denemeleri tükenmiş kayıt sayısı.</param>
/// <param name="LastSentAt">Son başarılı gönderim anı.</param>
/// <param name="LastError">Son hata mesajı.</param>
/// <param name="RecentlyFailed">Son 24 saatte gönderilemeyen kayıt sayısı.</param>
/// <param name="RecentError">Son 24 saatte gönderilemeyen son kaydın hatası.</param>
public sealed record NotificationHealth(
    int Pending,
    int Sent,
    int Failed,
    DateTimeOffset? LastSentAt,
    string? LastError,
    int RecentlyFailed = 0,
    string? RecentError = null);

/// <summary>Bildirim geçmişi filtreleri.</summary>
public sealed record NotificationQueryParameters
{
    /// <summary>Kanala göre filtre.</summary>
    public NotificationChannel? Channel { get; init; }

    /// <summary>Teslim durumuna göre filtre.</summary>
    public NotificationDeliveryStatus? Status { get; init; }

    /// <summary>Göreve göre filtre.</summary>
    public Guid? TaskRunId { get; init; }

    /// <summary>1 tabanlı sayfa numarası.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Sayfa boyutu.</summary>
    public int PageSize { get; init; } = 25;

    /// <summary>Sınırları güvenli aralığa çeker.</summary>
    public NotificationQueryParameters Normalized() => this with
    {
        Page = Page < 1 ? 1 : Page,
        PageSize = PageSize < 1 ? 25 : (PageSize > 200 ? 200 : PageSize),
    };
}

/// <summary>Serbest içerikli bildirim gönderme isteği.</summary>
/// <param name="Title">Başlık.</param>
/// <param name="Body">Gövde.</param>
/// <param name="Channel">Hedef kanal. Boşsa etkin tüm kanallara gider.</param>
/// <param name="Priority">Öncelik.</param>
/// <param name="Tags">Etiketler.</param>
/// <param name="ClickUrl">Tıklanınca açılacak adres.</param>
/// <param name="TaskRunId">İlişkilendirilecek görev.</param>
public sealed record SendNotificationRequest(
    string Title,
    string Body,
    NotificationChannel? Channel = null,
    NotificationPriority? Priority = null,
    IReadOnlyList<string>? Tags = null,
    string? ClickUrl = null,
    Guid? TaskRunId = null);

/// <summary>Bildirim kaydının dış temsili.</summary>
/// <param name="Id">Kayıt kimliği.</param>
/// <param name="TaskRunId">İlişkili görev.</param>
/// <param name="Channel">Kanal.</param>
/// <param name="Title">Başlık.</param>
/// <param name="Body">Gövde.</param>
/// <param name="Priority">Öncelik.</param>
/// <param name="Status">Teslim durumu.</param>
/// <param name="AttemptCount">Deneme sayısı.</param>
/// <param name="SentAt">Gönderim anı.</param>
/// <param name="LastError">Son hata.</param>
/// <param name="CreatedAt">Kuyruğa alınma anı.</param>
/// <param name="ClickUrl">Bildirime dokununca açılacak adres; tanımlı değilse boş.</param>
public sealed record NotificationResponse(
    Guid Id,
    Guid? TaskRunId,
    NotificationChannel Channel,
    string Title,
    string Body,
    NotificationPriority Priority,
    NotificationDeliveryStatus Status,
    int AttemptCount,
    DateTimeOffset? SentAt,
    string? LastError,
    DateTimeOffset CreatedAt,
    string? ClickUrl = null);

/// <summary>Bir kanalın canlı testini ister.</summary>
/// <param name="Channel">Test edilecek kanal.</param>
/// <param name="Message">Gönderilecek deneme mesajı.</param>
public sealed record TestProviderRequest(NotificationChannel Channel, string? Message = null);

/// <summary>Sağlayıcı test sonucu.</summary>
/// <param name="Channel">Test edilen kanal.</param>
/// <param name="IsSuccess">Başarılı mı.</param>
/// <param name="Error">Hata açıklaması.</param>
/// <param name="ElapsedMs">Geçen süre.</param>
public sealed record TestProviderResponse(
    NotificationChannel Channel,
    bool IsSuccess,
    string? Error,
    long ElapsedMs);

/// <summary>Geçmiş temizleme sonucu.</summary>
/// <param name="DeletedCount">Silinen kayıt sayısı.</param>
public sealed record ClearNotificationsResponse(int DeletedCount);

/// <summary>Kanal yapılandırmasının dış temsili.</summary>
/// <param name="Id">Kayıt kimliği.</param>
/// <param name="Channel">Kanal.</param>
/// <param name="Name">Ad.</param>
/// <param name="IsEnabled">Etkin mi.</param>
/// <param name="Settings">Kanala özgü ayarlar (gizli alanlar maskelenir).</param>
/// <param name="TriggerStatuses">Tetikleyici durumlar.</param>
/// <param name="MinimumPriority">Alt öncelik eşiği.</param>
/// <param name="IsProviderRegistered">Bu kanal için kayıtlı bir sağlayıcı var mı.</param>
public sealed record NotificationChannelResponse(
    Guid Id,
    NotificationChannel Channel,
    string Name,
    bool IsEnabled,
    IReadOnlyDictionary<string, string> Settings,
    IReadOnlyList<TaskRunStatus> TriggerStatuses,
    NotificationPriority MinimumPriority,
    bool IsProviderRegistered);

/// <summary>Kanal yapılandırması oluşturma/güncelleme isteği.</summary>
/// <param name="Channel">Kanal.</param>
/// <param name="Name">Ad.</param>
/// <param name="IsEnabled">Etkin mi.</param>
/// <param name="Settings">Kanala özgü ayarlar.</param>
/// <param name="TriggerStatuses">Tetikleyici durumlar. Boşsa terminal durumlar kullanılır.</param>
/// <param name="MinimumPriority">Alt öncelik eşiği.</param>
public sealed record SaveNotificationChannelRequest(
    NotificationChannel Channel,
    string Name,
    bool IsEnabled = true,
    Dictionary<string, string>? Settings = null,
    IReadOnlyList<TaskRunStatus>? TriggerStatuses = null,
    NotificationPriority? MinimumPriority = null);
