using AiTaskNotifier.Application.Features.Dashboard;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Dashboard;

public sealed class ErrorClassifierTests
{
    [Fact]
    public void Classify_istisna_tipini_ad_alanindan_ayirir()
    {
        ErrorClassifier.Classify("System.NullReferenceException: Object reference not set")
            .ShouldBe("NullReferenceException");
    }

    [Fact]
    public void Classify_ayni_hatayi_degisen_yol_ve_satirla_ayni_gruba_koyar()
    {
        // Aynı hata her koşuda farklı yol ve satır taşır; imza bunları düşürmezse
        // "en sık hata" listesi tek seferlik satırlarla dolar.
        var first = ErrorClassifier.Classify("Build failed at C:\\src\\Foo.cs line 42");
        var second = ErrorClassifier.Classify("Build failed at /home/ci/Bar.cs line 907");

        first.ShouldBe(second);
    }

    [Fact]
    public void Classify_kimlikleri_imzadan_duserir()
    {
        ErrorClassifier.Classify("Task 3f2504e0-4f89-41d3-9a0c-0305e82c3301 timed out")
            .ShouldBe(ErrorClassifier.Classify("Task 8b1f0e22-1111-2222-3333-444455556666 timed out"));
    }

    [Fact]
    public void Classify_yigin_izinde_yalnizca_ilk_satiri_okur()
    {
        ErrorClassifier.Classify("SqliteException: database is locked\n   at Foo.Bar()\n   at Baz.Qux()")
            .ShouldBe("SqliteException");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Classify_bos_mesaji_bilinmeyen_sayar(string? message)
    {
        ErrorClassifier.Classify(message).ShouldBe(ErrorClassifier.Unknown);
    }

    [Fact]
    public void Sample_metni_tek_satira_indirir_ve_kirpar()
    {
        var sample = ErrorClassifier.Sample("ilk satır\n\tikinci satır " + new string('x', 300));

        sample.ShouldStartWith("ilk satır ikinci satır");
        sample.ShouldNotContain("\n");
        sample.Length.ShouldBeLessThanOrEqualTo(160);
        sample.ShouldEndWith("…");
    }
}
