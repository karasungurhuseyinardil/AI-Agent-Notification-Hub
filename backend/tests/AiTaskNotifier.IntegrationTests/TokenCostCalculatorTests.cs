using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Infrastructure.Pricing;
using Microsoft.Extensions.Options;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Token maliyeti hesabı. Fiyatlar milyon token başına verildiği için hesap ölçek
/// hatasına açık; testler rakamı elle doğrulanabilir tutuyor.
/// </summary>
public sealed class TokenCostCalculatorTests
{
    private static TokenCostCalculator Build(Action<ModelPricingOptions>? configure = null)
    {
        var options = new ModelPricingOptions();
        configure?.Invoke(options);

        return new TokenCostCalculator(new StaticOptionsMonitor<ModelPricingOptions>(options));
    }

    private static ModelTokenUsage Usage(
        string? model,
        long input = 0,
        long output = 0,
        long cacheWrite = 0,
        long cacheRead = 0) =>
        new(model, input, output, cacheWrite, cacheRead, 1);

    [Fact]
    public void Girdi_ve_cikti_milyon_token_basina_fiyatlanir()
    {
        // Opus 5: girdi 5 USD, çıktı 25 USD / 1M token.
        var cost = Build().Calculate(Usage("claude-opus-5", input: 1_000_000, output: 200_000));

        cost.ShouldBe(5m + 5m); // 5 + (0.2 × 25)
    }

    [Fact]
    public void Onbellek_kalemleri_girdi_fiyatinin_carpani()
    {
        // Yazma girdinin 1.25 katı, okuma onda biri.
        var cost = Build().Calculate(Usage("claude-opus-5", cacheWrite: 1_000_000, cacheRead: 1_000_000));

        cost.ShouldBe(6.25m + 0.5m);
    }

    [Fact]
    public void Tarihli_surum_kendi_ailesinin_fiyatini_bulur()
    {
        var dated = Build().Calculate(Usage("claude-sonnet-4-5-20250929", input: 1_000_000));

        dated.ShouldBe(3m);
    }

    [Fact]
    public void Onek_eslesmesinde_en_uzun_anahtar_kazanir()
    {
        // "claude-opus-4" gibi kısa bir anahtar eklendiğinde 4-8 ona düşmemeli.
        var calculator = Build(options => options.Models["claude-opus-4"] = new ModelPrice(99m, 99m));

        calculator.Calculate(Usage("claude-opus-4-8", input: 1_000_000)).ShouldBe(5m);
    }

    [Fact]
    public void Bilinmeyen_model_fiyatlanmaz()
    {
        Build().Calculate(Usage("gpt-4o", input: 1_000_000)).ShouldBeNull();
        Build().Calculate(Usage(null, input: 1_000_000)).ShouldBeNull();
    }

    [Fact]
    public void Yedek_fiyat_tanimliysa_bilinmeyen_model_de_hesaplanir()
    {
        var calculator = Build(options => options.Fallback = new ModelPrice(2m, 10m));

        calculator.Calculate(Usage("kendi-modelim", input: 1_000_000, output: 1_000_000))
            .ShouldBe(12m);
    }

    [Fact]
    public void Toplam_fiyatlanamayan_gorevleri_ayri_sayar()
    {
        var result = Build().CalculateTotal(
        [
            Usage("claude-opus-5", input: 1_000_000),
            Usage("claude-haiku-4-5", input: 1_000_000),
            new ModelTokenUsage("bilinmeyen", 1_000_000, 0, 0, 0, TaskCount: 3),
        ]);

        result.CostUsd.ShouldBe(6m); // 5 + 1
        result.UnpricedTaskCount.ShouldBe(3);
    }

    /// <summary>Testlerin yeniden yükleme davranışına ihtiyacı yok; sabit değer yeter.</summary>
    private sealed class StaticOptionsMonitor<T> : IOptionsMonitor<T>
    {
        public StaticOptionsMonitor(T value) => CurrentValue = value;

        public T CurrentValue { get; }

        public T Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
