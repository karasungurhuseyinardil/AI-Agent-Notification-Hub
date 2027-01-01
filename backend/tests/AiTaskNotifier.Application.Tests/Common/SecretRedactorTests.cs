using System.Text;
using AiTaskNotifier.Application.Common;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Common;

// Örnekler parçalı yazılır: bütün hâlde olsalar depodaki sır taraması onları gerçek sanardı.
public sealed class SecretRedactorTests
{
    private const string Random40 = "aB3dE5fG7hJ9kL1mN3pQ5rS7tU9vW1xY3zA5bC7d";

    [Theory]
    [InlineData("gh" + "p_" + Random40)]
    [InlineData("github" + "_pat_" + Random40)]
    [InlineData("gl" + "pat-" + "aB3dE5fG7hJ9kL1mN3pQ")]
    [InlineData("sk" + "-ant-api03-" + Random40)]
    [InlineData("xkey" + "sib-" + "a1b2c3d4e5f6a1b2c3d4e5f6")]
    [InlineData("AK" + "IA" + "ABCDEFGHIJKLMNOP")]
    [InlineData("atn" + "_" + Random40 + "xyz")]
    [InlineData("ey" + "JhbGciOiJIUzI1NiJ9" + "." + "eyJzdWIiOiIxMjM0NTYifQ" + ".abcDEF123")]
    [InlineData(Random40 + "==")]
    public void Bilinen_anahtar_bicimleri_maskelenir(string secret) =>
        SecretRedactor.Redact($"şunu dene: {secret} olur mu").ShouldBe("şunu dene: [gizlendi] olur mu");

    [Theory]
    [InlineData("parola=Gizli12345 ile gir", "parola=[gizlendi] ile gir")]
    [InlineData("{\"apiKey\": \"abcd1234efgh\"}", "{\"apiKey\": \"[gizlendi]\"}")]
    [InlineData("Host=db;Username=u;Password=abcd1234;SSL", "Host=db;Username=u;Password=***;SSL")]
    [InlineData("postgres://u:kisa@sunucu/db", "postgres://u:***@sunucu/db")]
    public void Atanmis_parolanin_yalnizca_degeri_maskelenir(string text, string expected) =>
        SecretRedactor.Redact(text).ShouldBe(expected);

    [Fact]
    public void Ozel_anahtar_blogu_sonu_kesilmis_olsa_da_maskelenir()
    {
        var header = "-----BEGIN " + "PRIVATE KEY-----";

        SecretRedactor.Redact($"anahtar {header}\nMIIEabc").ShouldBe("anahtar [gizlendi]");
        SecretRedactor.Redact($"{header}\nMIIE\n-----END " + "PRIVATE KEY----- sonra").ShouldBe("[gizlendi] sonra");
    }

    [Fact]
    public void Base64_ile_yapistirilan_servis_hesabi_maskelenir()
    {
        var json = "{\n  \"type\": \"service_account\",\n  \"private_key_id\": \"124ad90d0f40\"\n}";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

        SecretRedactor.Redact(encoded).ShouldBe("[gizlendi]");
    }

    [Theory]
    [InlineData("3917595c0ffee3917595c0ffee3917595c0ffee0 commit'ini geri al")]
    [InlineData("görev 79d42a5c-1831-427c-9d93-78bd7c2066ea takıldı")]
    [InlineData("src/AiTaskNotifier.Application/Features/TaskRuns/TaskRunService2024Old1.cs dosyasını aç")]
    [InlineData("https://docs.google.com/document/d/1aB3dE5fG7hJ9kL1mN3pQ5rS7tU9vW1xY3zA5bC7d/edit özetle")]
    [InlineData("git@github.com:acme/store.git")]
    [InlineData("token: kullanılmadı, parola sıfırlama ekranını düzelt")]
    [InlineData("https://localhost:5130/api/tasks?token=yok")]
    [InlineData("Sprint 12: 3 test, 263 başarılı")]
    public void Siradan_metne_dokunulmaz(string text) =>
        SecretRedactor.Redact(text).ShouldBe(text);

    [Fact]
    public void Sonuc_metni_uzatmaz_ve_bos_deger_korunur()
    {
        SecretRedactor.Redact("pwd=abcdefg1").ShouldBe("pwd=***");
        SecretRedactor.Redact((string?)null).ShouldBeNull();
        SecretRedactor.Redact("").ShouldBe("");
    }

    [Fact]
    public void Uzun_metin_kisa_surede_taranir()
    {
        var text = string.Concat(Enumerable.Repeat("password password: aaaa https://a.b/c ", 110));

        SecretRedactor.Redact(text).ShouldBe(text);
        SecretRedactor.Redact(new string('a', 4000)).ShouldBe(new string('a', 4000));
    }
}
