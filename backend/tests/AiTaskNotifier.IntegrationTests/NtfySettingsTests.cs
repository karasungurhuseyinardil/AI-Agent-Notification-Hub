using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Infrastructure.Notifications.Ntfy;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// ntfy kanal ayarlarının çözümlenmesi. Öncelik düzleştirmesi telefondaki sıralamayı
/// belirlediği için varsayılanı ve kapatma yolu testle sabitleniyor.
/// </summary>
public sealed class NtfySettingsTests
{
    [Fact]
    public void Duzlestirme_ayari_yoksa_varsayilan_normal_onceliktir()
    {
        var settings = NtfySettings.Parse("""{"topic":"deneme"}""");

        settings.FlattenPriority.ShouldBe(NotificationPriority.Default);
    }

    [Theory]
    [InlineData("off")]
    [InlineData("None")]
    [InlineData("false")]
    [InlineData("0")]
    public void Kapatma_degerleri_duzlestirmeyi_iptal_eder(string raw)
    {
        var settings = NtfySettings.Parse($$"""{"topic":"deneme","flattenPriority":"{{raw}}"}""");

        settings.FlattenPriority.ShouldBeNull();
    }

    [Theory]
    [InlineData("4", NotificationPriority.High)]
    [InlineData("high", NotificationPriority.High)]
    [InlineData("Low", NotificationPriority.Low)]
    [InlineData("5", NotificationPriority.Urgent)]
    public void Seviye_sayiyla_da_adiyla_da_yazilabilir(string raw, NotificationPriority expected)
    {
        var settings = NtfySettings.Parse($$"""{"topic":"deneme","flattenPriority":"{{raw}}"}""");

        settings.FlattenPriority.ShouldBe(expected);
    }

    [Theory]
    [InlineData("9")]
    [InlineData("saçma")]
    public void Taninmayan_deger_varsayilana_duser(string raw)
    {
        var settings = NtfySettings.Parse($$"""{"topic":"deneme","flattenPriority":"{{raw}}"}""");

        settings.FlattenPriority.ShouldBe(NotificationPriority.Default);
    }

    /// <summary>
    /// Ayar sözlüğü <c>string</c> değerlerle çözülüyor: sayı yazılırsa çözümleme patlar ve
    /// konu dahil tüm ayarlar boşalırdı. <see cref="NtfySettings.ToJson"/> bu yüzden metin yazmalı.
    /// </summary>
    [Fact]
    public void ToJson_onceligi_metin_olarak_yazar_ve_geri_okunur()
    {
        var json = new NtfySettings
        {
            Topic = "deneme",
            FlattenPriority = NotificationPriority.High,
        }.ToJson();

        json.ShouldContain("\"flattenPriority\":\"4\"");
        NtfySettings.Parse(json).FlattenPriority.ShouldBe(NotificationPriority.High);
        NtfySettings.Parse(json).Topic.ShouldBe("deneme");
    }

    [Fact]
    public void ToJson_kapali_duzlestirmeyi_geri_okunabilir_yazar()
    {
        var json = new NtfySettings { Topic = "deneme", FlattenPriority = null }.ToJson();

        NtfySettings.Parse(json).FlattenPriority.ShouldBeNull();
        NtfySettings.Parse(json).Topic.ShouldBe("deneme");
    }
}
