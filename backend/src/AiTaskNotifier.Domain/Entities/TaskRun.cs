using AiTaskNotifier.Domain.Common;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Domain.Exceptions;
using AiTaskNotifier.Domain.Rules;

namespace AiTaskNotifier.Domain.Entities;

/// <summary>
/// Bir AI agent görevinin tam kaydı. Sistemin aggregate root'u.
/// </summary>
public sealed class TaskRun : BaseEntity, IAuditableEntity, IOwnedEntity
{
    /// <inheritdoc />
    public Guid? OwnerUserId { get; set; }

    /// <summary>Görevin insan tarafından okunabilir başlığı.</summary>
    public required string Title { get; set; }

    /// <summary>Görevin daha uzun açıklaması.</summary>
    public string? Description { get; set; }

    /// <summary>Görevin türü.</summary>
    public TaskKind Kind { get; set; } = TaskKind.Other;

    /// <summary>Görevin güncel durumu. Değiştirmek için <see cref="ApplyStatus"/> kullanılır.</summary>
    public TaskRunStatus Status { get; private set; } = TaskRunStatus.Pending;

    /// <summary>Bildirim önceliği; kanal sağlayıcıları bunu kendi ölçeğine çevirir.</summary>
    public NotificationPriority Priority { get; set; } = NotificationPriority.Default;

    /// <summary>
    /// Çağıran tarafın verdiği benzersiz kimlik. Aynı değerle ikinci kez task açılırsa
    /// mevcut kayıt döner (idempotency).
    /// </summary>
    public string? ExternalId { get; set; }

    // --- Bağlam ---

    /// <summary>Proje veya depo adı (ör. "Cosmalyze").</summary>
    public string? Project { get; set; }

    /// <summary>Git dalı.</summary>
    public string? Branch { get; set; }

    /// <summary>Git commit SHA'sı.</summary>
    public string? CommitSha { get; set; }

    /// <summary>Görevi çalıştıran makinenin adı.</summary>
    public string? MachineName { get; set; }

    /// <summary>Görevi çalıştıran agent (ör. "claude-code").</summary>
    public string? AgentName { get; set; }

    /// <summary>Kullanılan AI modeli (ör. "claude-opus-5").</summary>
    public string? AiModel { get; set; }

    /// <summary>Kullanılan prompt/şablon adı.</summary>
    public string? PromptName { get; set; }

    // --- Zaman ---

    /// <summary>Görevin başlangıç anı (UTC).</summary>
    public DateTimeOffset StartedAt { get; set; }

    /// <summary>Görevin bitiş anı (UTC). Terminal duruma geçince dolar.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Toplam süre (milisaniye). Terminal duruma geçince hesaplanır.</summary>
    public long? DurationMs { get; private set; }

    /// <summary>
    /// Son yaşam sinyali. Durum güncellemesi veya log yazımı bunu tazeler;
    /// zaman aşımı gözcüsü bu alana bakar.
    /// </summary>
    public DateTimeOffset LastHeartbeatAt { get; set; }

    /// <summary>
    /// Bu göreve özgü sessizlik toleransı (dakika). Belirtilmezse sistem varsayılanı geçerlidir.
    /// <c>0</c> verilirse görev zaman aşımına uğratılmaz — saatlerce sürebilen işler için.
    /// </summary>
    public int? TimeoutMinutes { get; set; }

    // --- Sonuç ---

    /// <summary>Görev sonucunun kısa özeti.</summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Görev, işini bitirdiği için değil kullanıcı durdurduğu için kapandı mı.
    /// Durum yine <see cref="TaskRunStatus.Succeeded"/> kalır — iş yarıda kesilse de
    /// o ana kadar yapılanlar geçerlidir ve panelde başarısız görünmesi yanıltıcı olurdu.
    /// Ayrı alan olarak duruyor: özetteki metne bakarak karar vermek kırılgan olurdu.
    /// </summary>
    public bool InterruptedByUser { get; set; }

    /// <summary>Hata mesajı (varsa).</summary>
    public string? ErrorMessage { get; set; }

    /// <summary>Hatanın oluştuğu dosya.</summary>
    public string? ErrorFile { get; set; }

    /// <summary>Hatanın oluştuğu satır.</summary>
    public int? ErrorLine { get; set; }

    /// <summary>Değişen dosya sayısı.</summary>
    public int? ChangedFileCount { get; set; }

    /// <summary>Geçen test sayısı.</summary>
    public int? TestsPassed { get; set; }

    /// <summary>Toplam test sayısı.</summary>
    public int? TestsTotal { get; set; }

    /// <summary>Tüketilen girdi token sayısı.</summary>
    public long? InputTokens { get; set; }

    /// <summary>Üretilen çıktı token sayısı.</summary>
    public long? OutputTokens { get; set; }

    /// <summary>
    /// Önbelleğe yazılan girdi token sayısı. Claude Code gibi araçlarda asıl hacim
    /// burada ve <see cref="CacheReadTokens"/> içindedir; yalnızca
    /// <see cref="InputTokens"/> raporlanırsa tüketim olduğundan çok küçük görünür.
    /// </summary>
    public long? CacheCreationTokens { get; set; }

    /// <summary>Önbellekten okunan girdi token sayısı.</summary>
    public long? CacheReadTokens { get; set; }

    /// <summary>Görevin toplam token tüketimi. Hiçbiri bildirilmemişse <see langword="null"/>.</summary>
    public long? TotalTokens =>
        InputTokens is null && OutputTokens is null && CacheCreationTokens is null && CacheReadTokens is null
            ? null
            : (InputTokens ?? 0) + (OutputTokens ?? 0) + (CacheCreationTokens ?? 0) + (CacheReadTokens ?? 0);

    /// <summary>Tahmini maliyet (USD).</summary>
    public decimal? CostUsd { get; set; }

    /// <summary>Şemaya bağlanmayan serbest biçimli ek veri (JSON).</summary>
    public string? MetadataJson { get; set; }

    // --- Denetim ---

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAt { get; set; }

    // --- İlişkiler ---

    /// <summary>Göreve iliştirilmiş log satırları.</summary>
    public ICollection<TaskLog> Logs { get; set; } = [];

    /// <summary>Görevin durum geçiş geçmişi.</summary>
    public ICollection<TaskStatusHistory> StatusHistory { get; set; } = [];

    /// <summary>Görev nedeniyle üretilmiş bildirimler.</summary>
    public ICollection<NotificationRecord> Notifications { get; set; } = [];

    // --- Hesaplanan ---

    /// <summary>Görev terminal durumda mı.</summary>
    public bool IsTerminal => TaskStatusRules.IsTerminal(Status);

    /// <summary>Görev şu an çalışıyor mu.</summary>
    public bool IsActive => TaskStatusRules.IsActive(Status);

    /// <summary>
    /// Durum geçişini uygular ve geçmiş kaydını üretir.
    /// Terminal duruma geçişte bitiş zamanı ve süre otomatik hesaplanır.
    /// </summary>
    /// <param name="next">Hedef durum.</param>
    /// <param name="now">Geçiş anı (UTC).</param>
    /// <param name="note">Geçişe iliştirilecek serbest not.</param>
    /// <returns>
    /// Üretilen geçiş kaydı; durum zaten <paramref name="next"/> ise <see langword="null"/>.
    /// </returns>
    /// <exception cref="InvalidStatusTransitionException">Geçiş kurallara aykırıysa.</exception>
    public TaskStatusHistory? ApplyStatus(TaskRunStatus next, DateTimeOffset now, string? note = null)
    {
        if (!TaskStatusRules.CanTransition(Status, next))
        {
            throw new InvalidStatusTransitionException(Status, next);
        }

        LastHeartbeatAt = now;

        if (Status == next)
        {
            return null;
        }

        var previous = Status;
        var previousChangedAt = LastStatusChangedAt();

        Status = next;

        if (TaskStatusRules.IsTerminal(next))
        {
            CompletedAt = now;
            DurationMs = (long)(now - StartedAt).TotalMilliseconds;
        }

        var history = new TaskStatusHistory
        {
            TaskRunId = Id,
            FromStatus = previous,
            ToStatus = next,
            Note = note,
            OccurredAt = now,
            DurationInPreviousStatusMs = previousChangedAt is null
                ? (long)(now - StartedAt).TotalMilliseconds
                : (long)(now - previousChangedAt.Value).TotalMilliseconds,
        };

        StatusHistory.Add(history);
        return history;
    }

    /// <summary>
    /// Göreve log satırı ekler ve yaşam sinyalini tazeler.
    /// </summary>
    /// <param name="level">Log seviyesi.</param>
    /// <param name="message">Log içeriği.</param>
    /// <param name="now">Yazım anı (UTC).</param>
    /// <param name="source">Logu üreten bileşen.</param>
    /// <returns>Oluşturulan log kaydı.</returns>
    public TaskLog AddLog(TaskLogLevel level, string message, DateTimeOffset now, string? source = null)
    {
        var log = new TaskLog
        {
            TaskRunId = Id,
            Level = level,
            Message = message,
            Source = source,
            CreatedAt = now,
        };

        Logs.Add(log);
        LastHeartbeatAt = now;
        return log;
    }

    private DateTimeOffset? LastStatusChangedAt()
    {
        DateTimeOffset? latest = null;

        foreach (var entry in StatusHistory)
        {
            if (latest is null || entry.OccurredAt > latest.Value)
            {
                latest = entry.OccurredAt;
            }
        }

        return latest;
    }
}
