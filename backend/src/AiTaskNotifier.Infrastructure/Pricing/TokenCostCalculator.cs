using AiTaskNotifier.Application.Abstractions.Pricing;
using AiTaskNotifier.Application.Contracts.Dashboard;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Pricing;

/// <inheritdoc cref="ITokenCostCalculator" />
public sealed class TokenCostCalculator : ITokenCostCalculator
{
    /// <summary>Fiyatlar milyon token başına verilir.</summary>
    private const decimal TokensPerPriceUnit = 1_000_000m;

    private readonly IOptionsMonitor<ModelPricingOptions> _options;

    /// <summary>Yeni bir <see cref="TokenCostCalculator"/> oluşturur.</summary>
    /// <param name="options">Fiyat tablosu.</param>
    public TokenCostCalculator(IOptionsMonitor<ModelPricingOptions> options)
    {
        _options = options;
    }

    /// <inheritdoc />
    public decimal? Calculate(ModelTokenUsage usage)
    {
        ArgumentNullException.ThrowIfNull(usage);

        var settings = _options.CurrentValue;
        var price = Resolve(settings, usage.Model);

        if (price is null)
        {
            return null;
        }

        var cacheWrite = price.CacheWritePerMillion ?? price.InputPerMillion * settings.CacheWriteMultiplier;
        var cacheRead = price.CacheReadPerMillion ?? price.InputPerMillion * settings.CacheReadMultiplier;

        var total =
            usage.InputTokens * price.InputPerMillion
            + usage.OutputTokens * price.OutputPerMillion
            + usage.CacheCreationTokens * cacheWrite
            + usage.CacheReadTokens * cacheRead;

        return total / TokensPerPriceUnit;
    }

    /// <inheritdoc />
    public TokenCostResult CalculateTotal(IEnumerable<ModelTokenUsage> usages)
    {
        ArgumentNullException.ThrowIfNull(usages);

        var cost = 0m;
        var unpriced = 0;

        foreach (var usage in usages)
        {
            var amount = Calculate(usage);

            if (amount is null)
            {
                unpriced += usage.TaskCount;
                continue;
            }

            cost += amount.Value;
        }

        // Kuruşun altını taşımak raporu okunmaz yapıyor; dört hane hem küçük görevlerin
        // maliyetini görünür tutuyor hem de toplamı yuvarlama gürültüsünden koruyor.
        return new TokenCostResult(Math.Round(cost, 4, MidpointRounding.AwayFromZero), unpriced);
    }

    /// <summary>
    /// Modelin fiyatını bulur: önce tam ad, sonra en uzun eşleşen önek, en sonda yedek fiyat.
    /// Önek eşleşmesi tarihli sürümleri (<c>claude-sonnet-4-5-20250929</c>) ailesine bağlar;
    /// en uzun eşleşme seçilir, yoksa <c>claude-opus-4-8</c> yanlışlıkla <c>claude-opus-4</c>
    /// fiyatına düşerdi.
    /// </summary>
    private static ModelPrice? Resolve(ModelPricingOptions settings, string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            return settings.Fallback;
        }

        var name = model.Trim();

        if (settings.Models.TryGetValue(name, out var exact))
        {
            return exact;
        }

        ModelPrice? best = null;
        var bestLength = 0;

        foreach (var (key, price) in settings.Models)
        {
            if (key.Length > bestLength && name.StartsWith(key, StringComparison.OrdinalIgnoreCase))
            {
                best = price;
                bestLength = key.Length;
            }
        }

        return best ?? settings.Fallback;
    }
}
