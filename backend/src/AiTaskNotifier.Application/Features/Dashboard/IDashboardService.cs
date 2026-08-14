using AiTaskNotifier.Application.Contracts.Dashboard;

namespace AiTaskNotifier.Application.Features.Dashboard;

/// <summary>
/// Dashboard için toplu istatistik üretir.
/// </summary>
public interface IDashboardService
{
    /// <summary>Panelin ihtiyaç duyduğu tüm sayaçları tek yanıtta döner.</summary>
    /// <param name="recentCount">Yanıta eklenecek son görev sayısı.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<DashboardStatsResponse> GetStatsAsync(int recentCount = 100, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verilen gün sayısı kadar geriye giden trendi, ortalama süreyi ve en sık hataları döner.
    /// </summary>
    /// <param name="days">Pencere uzunluğu (gün). Sınırların dışındaki değer kırpılır.</param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TaskAnalyticsResponse> GetAnalyticsAsync(int days = 14, CancellationToken cancellationToken = default);
}
