using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Domain.Entities;

namespace AiTaskNotifier.Application.Abstractions.Dashboard;

/// <summary>
/// Token tüketiminin gün ve hafta toplamlarını okur. Aynı pencere tanımı hem panelde
/// hem bildirim metninde kullanılsın diye tek yerde durur.
/// </summary>
public interface ITokenUsageReader
{
    /// <summary>Bugünkü ve son 7 gündeki toplamları döner.</summary>
    /// <param name="pending">
    /// Henüz kaydedilmemiş görev. Bildirim metni görev veritabanına yazılmadan önce
    /// üretiliyor; bu görev verilirse toplamdan dışlanıp bellekteki değerleriyle eklenir,
    /// böylece biten görev kendi bildiriminde eksik de sayılmaz çift de sayılmaz.
    /// </param>
    /// <param name="cancellationToken">İptal belirteci.</param>
    Task<TokenUsageSummary> GetSummaryAsync(
        TaskRun? pending = null,
        CancellationToken cancellationToken = default);
}
