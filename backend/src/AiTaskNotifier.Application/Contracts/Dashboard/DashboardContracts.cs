using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Enums;

namespace AiTaskNotifier.Application.Contracts.Dashboard;

/// <summary>
/// Depo katmanının tek turda hesapladığı ham sayaçlar.
/// </summary>
/// <param name="CountsByStatus">Duruma göre görev sayıları.</param>
/// <param name="TotalCount">Toplam görev sayısı.</param>
/// <param name="TodayCount">Bugün başlayan görev sayısı.</param>
/// <param name="TotalDurationMs">Tamamlanmış görevlerin toplam süresi.</param>
/// <param name="CompletedCount">Süresi hesaplanmış görev sayısı.</param>
public sealed record TaskRunStatistics(
    IReadOnlyDictionary<TaskRunStatus, int> CountsByStatus,
    int TotalCount,
    int TodayCount,
    long TotalDurationMs,
    int CompletedCount);

/// <summary>
/// Analitik hesabının tek bir görevden ihtiyaç duyduğu alanlar.
/// <para>
/// Trend ve hata dökümü aynı pencereyi geziyor; iki ayrı sorgu atmak yerine gereken dört
/// alan tek turda okunuyor. Tam varlık çekilmiyor: pencere binlerce görev içerebilir ve
/// açıklama/özet alanları belleği gereksiz şişirirdi.
/// </para>
/// </summary>
/// <param name="StartedAt">Görevin başlangıcı; gün kovası buna göre seçilir.</param>
/// <param name="Status">Son durumu.</param>
/// <param name="DurationMs">Süresi; hâlâ çalışan görevde <see langword="null"/>.</param>
/// <param name="ErrorMessage">Hata mesajı; sınıflandırma bunu okur.</param>
public sealed record TaskOutcomeSample(
    DateTimeOffset StartedAt,
    TaskRunStatus Status,
    long? DurationMs,
    string? ErrorMessage);

/// <summary>
/// Bir günün özeti.
/// </summary>
/// <param name="Date">Günün UTC tarihi (<c>yyyy-MM-dd</c>).</param>
/// <param name="TotalCount">O gün başlayan görev sayısı.</param>
/// <param name="SucceededCount">Başarıyla biten görev sayısı.</param>
/// <param name="FailedCount">Hata ve zaman aşımı sayısı.</param>
/// <param name="SuccessRate">Başarı oranı (0-1); biten görev yoksa 0.</param>
/// <param name="AverageDurationMs">Süresi ölçülmüş görevlerin ortalaması.</param>
public sealed record DailyTaskTrendPoint(
    string Date,
    int TotalCount,
    int SucceededCount,
    int FailedCount,
    double SuccessRate,
    long AverageDurationMs);

/// <summary>
/// Aynı imzaya düşen hataların toplamı.
/// </summary>
/// <param name="Signature">Sınıflandırma anahtarı; genelde istisna tipi.</param>
/// <param name="Count">Pencerede kaç kez görüldüğü.</param>
/// <param name="LastSeenAt">En son ne zaman görüldüğü.</param>
/// <param name="SampleMessage">Örnek hata metni (kırpılmış).</param>
public sealed record ErrorGroup(
    string Signature,
    int Count,
    DateTimeOffset LastSeenAt,
    string SampleMessage);

/// <summary>
/// Analitik ekranının tek istekte ihtiyaç duyduğu her şey.
/// </summary>
/// <param name="Days">Pencerenin uzunluğu (gün).</param>
/// <param name="FromUtc">Pencerenin başlangıcı.</param>
/// <param name="TotalCount">Penceredeki görev sayısı.</param>
/// <param name="SucceededCount">Başarılı görev sayısı.</param>
/// <param name="FailedCount">Hata ve zaman aşımı sayısı.</param>
/// <param name="SuccessRate">Pencerenin başarı oranı (0-1).</param>
/// <param name="AverageDurationMs">Pencerenin ortalama görev süresi.</param>
/// <param name="Daily">Gün gün trend; görev olmayan günler de sıfırla yer alır.</param>
/// <param name="TopErrors">En sık görülen hata sınıfları.</param>
/// <param name="GeneratedAt">İstatistiğin üretildiği an.</param>
public sealed record TaskAnalyticsResponse(
    int Days,
    DateTimeOffset FromUtc,
    int TotalCount,
    int SucceededCount,
    int FailedCount,
    double SuccessRate,
    long AverageDurationMs,
    IReadOnlyList<DailyTaskTrendPoint> Daily,
    IReadOnlyList<ErrorGroup> TopErrors,
    DateTimeOffset GeneratedAt);

/// <summary>
/// Bir zaman penceresindeki token tüketimi.
/// </summary>
/// <param name="InputTokens">Girdi token toplamı.</param>
/// <param name="OutputTokens">Çıktı token toplamı.</param>
/// <param name="CacheCreationTokens">Önbelleğe yazılan girdi token toplamı.</param>
/// <param name="CacheReadTokens">Önbellekten okunan girdi token toplamı.</param>
/// <param name="TaskCount">Toplama katkı veren görev sayısı.</param>
/// <param name="CostUsd">
/// Pencerenin USD maliyeti. Fiyatı tanımlı olmayan modellerin tüketimi bu toplama girmez;
/// <see cref="UnpricedTaskCount"/> kaç görevin dışarıda kaldığını söyler.
/// </param>
/// <param name="UnpricedTaskCount">Modeli bilinmediği için fiyatlanamayan görev sayısı.</param>
public sealed record TokenUsageTotals(
    long InputTokens,
    long OutputTokens,
    long CacheCreationTokens,
    long CacheReadTokens,
    int TaskCount,
    decimal CostUsd = 0m,
    int UnpricedTaskCount = 0)
{
    /// <summary>Boş pencere.</summary>
    public static TokenUsageTotals Empty { get; } = new(0, 0, 0, 0, 0);

    /// <summary>Dört kalemin toplamı.</summary>
    public long TotalTokens => InputTokens + OutputTokens + CacheCreationTokens + CacheReadTokens;
}

/// <summary>
/// Tek bir modelin bir penceredeki tüketimi. Maliyet model başına farklı fiyatlandığı için
/// toplam tek kalemde hesaplanamaz; fiyatlandırma bu kırılımı gezer.
/// </summary>
/// <param name="Model">Modelin adı; görev modelini bildirmemişse <see langword="null"/>.</param>
/// <param name="InputTokens">Girdi token toplamı.</param>
/// <param name="OutputTokens">Çıktı token toplamı.</param>
/// <param name="CacheCreationTokens">Önbelleğe yazılan girdi token toplamı.</param>
/// <param name="CacheReadTokens">Önbellekten okunan girdi token toplamı.</param>
/// <param name="TaskCount">Bu modele ait görev sayısı.</param>
public sealed record ModelTokenUsage(
    string? Model,
    long InputTokens,
    long OutputTokens,
    long CacheCreationTokens,
    long CacheReadTokens,
    int TaskCount);

/// <summary>
/// Token tüketiminin gün ve hafta özeti. Bildirim metnine ve panele aynı kaynaktan gider.
/// </summary>
/// <param name="Today">Yerel takvim gününün başından beri.</param>
/// <param name="LastSevenDays">Son 7 günün kayan penceresi.</param>
public sealed record TokenUsageSummary(TokenUsageTotals Today, TokenUsageTotals LastSevenDays);

/// <summary>
/// Dashboard ekranının tek istekte ihtiyaç duyduğu her şey.
/// </summary>
/// <param name="ActiveCount">Çalışan görev sayısı.</param>
/// <param name="PendingCount">Henüz başlamamış görev sayısı.</param>
/// <param name="WaitingCount">Bekleyen görev sayısı.</param>
/// <param name="SucceededCount">Başarılı görev sayısı.</param>
/// <param name="FailedCount">Hatalı görev sayısı (zaman aşımı dâhil).</param>
/// <param name="CancelledCount">İptal edilmiş görev sayısı.</param>
/// <param name="TotalCount">Toplam görev sayısı.</param>
/// <param name="TodayCount">Bugünkü görev sayısı.</param>
/// <param name="TotalDurationMs">Toplam çalışma süresi.</param>
/// <param name="AverageDurationMs">Ortalama görev süresi.</param>
/// <param name="SuccessRate">Başarı oranı (0-1).</param>
/// <param name="LongestTask">En uzun süren görev.</param>
/// <param name="LatestFailure">En son hata alan görev.</param>
/// <param name="RecentTasks">Son görevler.</param>
/// <param name="Notifications">Bildirim kuyruğu sağlığı.</param>
/// <param name="TokenUsage">Gün ve hafta token tüketimi.</param>
/// <param name="GeneratedAt">İstatistiğin üretildiği an.</param>
public sealed record DashboardStatsResponse(
    int ActiveCount,
    int PendingCount,
    int WaitingCount,
    int SucceededCount,
    int FailedCount,
    int CancelledCount,
    int TotalCount,
    int TodayCount,
    long TotalDurationMs,
    long AverageDurationMs,
    double SuccessRate,
    TaskRunSummaryResponse? LongestTask,
    TaskRunSummaryResponse? LatestFailure,
    IReadOnlyList<TaskRunSummaryResponse> RecentTasks,
    NotificationHealth Notifications,
    TokenUsageSummary TokenUsage,
    DateTimeOffset GeneratedAt);
