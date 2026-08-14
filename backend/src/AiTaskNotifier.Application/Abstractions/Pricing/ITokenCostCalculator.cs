using AiTaskNotifier.Application.Contracts.Dashboard;

namespace AiTaskNotifier.Application.Abstractions.Pricing;

/// <summary>
/// Token tüketimini paraya çevirir. Fiyatlar model başına farklı olduğu için hesap
/// tek toplamdan değil, model kırılımından yapılır.
/// </summary>
public interface ITokenCostCalculator
{
    /// <summary>Tek bir modelin tüketiminin USD karşılığı; model fiyatlanamıyorsa <see langword="null"/>.</summary>
    /// <param name="usage">Modelin token toplamları.</param>
    decimal? Calculate(ModelTokenUsage usage);

    /// <summary>
    /// Model kırılımını gezip toplam maliyeti ve fiyatlanamayan görev sayısını döner.
    /// </summary>
    /// <param name="usages">Model başına tüketim.</param>
    TokenCostResult CalculateTotal(IEnumerable<ModelTokenUsage> usages);
}

/// <summary>Bir pencerenin maliyet sonucu.</summary>
/// <param name="CostUsd">Fiyatı bilinen modellerin toplam maliyeti.</param>
/// <param name="UnpricedTaskCount">Fiyatı bilinmediği için hesaba katılmayan görev sayısı.</param>
public readonly record struct TokenCostResult(decimal CostUsd, int UnpricedTaskCount);
