using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.Tasks;

/// <summary>
/// Liste görünümleri için hafif görev temsili.
/// </summary>
/// <param name="Id">Görev kimliği.</param>
/// <param name="Title">Başlık.</param>
/// <param name="Kind">Tür.</param>
/// <param name="Status">Durum.</param>
/// <param name="Priority">Öncelik.</param>
/// <param name="Project">Proje.</param>
/// <param name="Branch">Dal.</param>
/// <param name="MachineName">Makine.</param>
/// <param name="AgentName">Agent.</param>
/// <param name="StartedAt">Başlangıç.</param>
/// <param name="CompletedAt">Bitiş.</param>
/// <param name="DurationMs">Süre (ms).</param>
/// <param name="IsTerminal">Görev bitti mi.</param>
/// <param name="InterruptedByUser">Görev kullanıcı tarafından durdurulduğu için mi kapandı.</param>
/// <param name="ErrorMessage">Hata mesajı.</param>
public sealed record TaskRunSummaryResponse(
    Guid Id,
    string Title,
    TaskKind Kind,
    TaskRunStatus Status,
    NotificationPriority Priority,
    string? Project,
    string? Branch,
    string? MachineName,
    string? AgentName,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    long? DurationMs,
    bool IsTerminal,
    bool InterruptedByUser,
    string? ErrorMessage);

/// <summary>
/// Görevin tam ayrıntısı.
/// </summary>
/// <param name="Id">Görev kimliği.</param>
/// <param name="Title">Başlık.</param>
/// <param name="Description">Açıklama.</param>
/// <param name="Kind">Tür.</param>
/// <param name="Status">Durum.</param>
/// <param name="Priority">Öncelik.</param>
/// <param name="ExternalId">Dış kimlik.</param>
/// <param name="Project">Proje.</param>
/// <param name="Branch">Dal.</param>
/// <param name="CommitSha">Commit.</param>
/// <param name="MachineName">Makine.</param>
/// <param name="AgentName">Agent.</param>
/// <param name="AiModel">AI modeli.</param>
/// <param name="PromptName">Prompt adı.</param>
/// <param name="StartedAt">Başlangıç.</param>
/// <param name="CompletedAt">Bitiş.</param>
/// <param name="DurationMs">Süre (ms).</param>
/// <param name="LastHeartbeatAt">Son yaşam sinyali.</param>
/// <param name="TimeoutMinutes">Sessizlik toleransı (dakika).</param>
/// <param name="Summary">Sonuç özeti.</param>
/// <param name="InterruptedByUser">Görev kullanıcı tarafından durdurulduğu için mi kapandı.</param>
/// <param name="ErrorMessage">Hata mesajı.</param>
/// <param name="ErrorFile">Hata dosyası.</param>
/// <param name="ErrorLine">Hata satırı.</param>
/// <param name="ChangedFileCount">Değişen dosya sayısı.</param>
/// <param name="TestsPassed">Geçen test.</param>
/// <param name="TestsTotal">Toplam test.</param>
/// <param name="InputTokens">Girdi token.</param>
/// <param name="OutputTokens">Çıktı token.</param>
/// <param name="CacheCreationTokens">Önbelleğe yazılan girdi token.</param>
/// <param name="CacheReadTokens">Önbellekten okunan girdi token.</param>
/// <param name="TotalTokens">Dört kalemin toplamı.</param>
/// <param name="CostUsd">Maliyet.</param>
/// <param name="Metadata">Ek veri.</param>
/// <param name="IsTerminal">Görev bitti mi.</param>
/// <param name="CreatedAt">Kayıt anı.</param>
/// <param name="UpdatedAt">Son güncelleme.</param>
/// <param name="StatusHistory">Durum geçmişi.</param>
/// <param name="RepositoryUrl">Deponun tarayıcıda açılabilir adresi.</param>
/// <param name="CommitUrl">Commit'in adresi.</param>
/// <param name="BranchUrl">Dalın adresi.</param>
/// <param name="PullRequestUrl">İlişkili pull request / merge request adresi.</param>
public sealed record TaskRunDetailResponse(
    Guid Id,
    string Title,
    string? Description,
    TaskKind Kind,
    TaskRunStatus Status,
    NotificationPriority Priority,
    string? ExternalId,
    string? Project,
    string? Branch,
    string? CommitSha,
    string? MachineName,
    string? AgentName,
    string? AiModel,
    string? PromptName,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    long? DurationMs,
    DateTimeOffset LastHeartbeatAt,
    int? TimeoutMinutes,
    string? Summary,
    bool InterruptedByUser,
    string? ErrorMessage,
    string? ErrorFile,
    int? ErrorLine,
    int? ChangedFileCount,
    int? TestsPassed,
    int? TestsTotal,
    long? InputTokens,
    long? OutputTokens,
    long? CacheCreationTokens,
    long? CacheReadTokens,
    long? TotalTokens,
    decimal? CostUsd,
    IReadOnlyDictionary<string, string>? Metadata,
    bool IsTerminal,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<TaskStatusHistoryResponse> StatusHistory,

    // Bağlantılar depoda saklanmıyor, uzak adresten türetiliyor: aynı görev farklı
    // sağlayıcıya taşınsa bile kayıt değil, üretim kuralı değişir.
    string? RepositoryUrl = null,
    string? CommitUrl = null,
    string? BranchUrl = null,
    string? PullRequestUrl = null);

/// <summary>Tek durum geçişi.</summary>
/// <param name="FromStatus">Önceki durum.</param>
/// <param name="ToStatus">Yeni durum.</param>
/// <param name="Note">Not.</param>
/// <param name="OccurredAt">Geçiş anı.</param>
/// <param name="DurationInPreviousStatusMs">Önceki durumda geçen süre.</param>
public sealed record TaskStatusHistoryResponse(
    TaskRunStatus FromStatus,
    TaskRunStatus ToStatus,
    string? Note,
    DateTimeOffset OccurredAt,
    long DurationInPreviousStatusMs);

/// <summary>Tek log satırı.</summary>
/// <param name="Id">Log kimliği.</param>
/// <param name="Level">Seviye.</param>
/// <param name="Message">İçerik.</param>
/// <param name="Source">Kaynak.</param>
/// <param name="CreatedAt">Yazım anı.</param>
public sealed record TaskLogResponse(
    Guid Id,
    TaskLogLevel Level,
    string Message,
    string? Source,
    DateTimeOffset CreatedAt);
