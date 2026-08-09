using AiTaskNotifier.Application.Common;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Common;

public sealed class DurationFormatterTests
{
    [Theory]
    [InlineData(0, "0 ms")]
    [InlineData(450, "450 ms")]
    [InlineData(12_000, "12 saniye")]
    [InlineData(60_000, "1 dakika")]
    [InlineData(1_080_000, "18 dakika")]
    [InlineData(195_000, "3 dk 15 sn")]
    [InlineData(3_600_000, "1 saat")]
    [InlineData(7_500_000, "2 sa 5 dk")]
    public void Humanize_beklenen_metni_uretir(long milliseconds, string expected) =>
        DurationFormatter.Humanize(milliseconds).ShouldBe(expected);

    [Fact]
    public void Humanize_negatif_degeri_sifir_kabul_eder() =>
        DurationFormatter.Humanize(-5).ShouldBe("0 ms");
}
