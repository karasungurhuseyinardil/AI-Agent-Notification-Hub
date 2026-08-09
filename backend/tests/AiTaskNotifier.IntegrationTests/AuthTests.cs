using System.Net;
using AiTaskNotifier.Application.Contracts.Auth;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Panel oturumunun davranışı: giriş, çerezle erişim, çıkış ve kimlik sızdırmama.
/// </summary>
public sealed class AuthTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public AuthTests(ApiFactory factory) => _factory = factory;

    private static object Credentials(string? email = null, string? password = null) => new
    {
        email = email ?? ApiFactory.UserEmail,
        password = password ?? ApiFactory.UserPassword,
    };

    [Fact]
    public async Task Dogru_kimlikle_giris_oturum_cerezi_yazar()
    {
        using var client = _factory.CreateCookieClient();

        var response = await client.PostJsonAsync("/api/auth/login", Credentials());
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var user = await response.ReadAsync<CurrentUserResponse>();
        user.Email.ShouldBe(ApiFactory.UserEmail);

        response.Headers.TryGetValues("Set-Cookie", out var cookies).ShouldBeTrue();
        cookies!.ShouldContain(cookie => cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Oturum_cerezi_api_anahtari_olmadan_erisim_verir()
    {
        using var client = _factory.CreateCookieClient();

        (await client.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await client.PostJsonAsync("/api/auth/login", Credentials())).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Aynı istemci artık çerezi taşıyor; API anahtarı hiç verilmedi.
        (await client.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Cikis_sonrasi_oturum_duser()
    {
        using var client = _factory.CreateCookieClient();

        await client.PostJsonAsync("/api/auth/login", Credentials());

        (await client.PostAsync("/api/auth/logout", content: null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Yanlis_parola_401_doner_ve_cerez_yazmaz()
    {
        using var client = _factory.CreateCookieClient();

        var response = await client.PostJsonAsync("/api/auth/login", Credentials(password: "yanlış-parola"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task Bilinmeyen_ve_yanlis_parolali_kullanici_ayni_cevabi_alir()
    {
        using var client = _factory.CreateCookieClient();

        var unknown = await client.PostJsonAsync("/api/auth/login", Credentials(email: "yok@atn.local"));
        var wrongPassword = await client.PostJsonAsync("/api/auth/login", Credentials(password: "yanlış"));

        // Kayıtlı e-postaları taramaya izin verecek bir fark olmamalı.
        unknown.StatusCode.ShouldBe(wrongPassword.StatusCode);
        (await unknown.Content.ReadAsStringAsync()).ShouldBe(await wrongPassword.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Bos_alanlar_422_doner()
    {
        using var client = _factory.CreateCookieClient();

        var response = await client.PostJsonAsync("/api/auth/login", new { email = "", password = "" });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Api_anahtari_panel_oturumu_politikasini_gecemez()
    {
        using var client = _factory.CreateAuthenticatedClient();

        // Anahtar tüm görev uç noktalarını açar ama "kim oturum açtı" sorusunun cevabı
        // değildir; /api/auth/me yalnızca çerez şemasını kabul eder.
        (await client.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Parola_degistirmek_oturumu_dusurur()
    {
        // Bu test kendi kullanıcısını bozmasın diye ayrı bir uygulama örneği açıyor:
        // parola değişince sınıftaki diğer testlerin kimliği geçersizleşirdi.
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        await client.PostJsonAsync("/api/auth/login", Credentials());

        var response = await client.PostJsonAsync("/api/auth/change-password", new
        {
            currentPassword = ApiFactory.UserPassword,
            newPassword = "yeni-parola-yeterince-uzun",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Eski parola artık çalışmamalı, yenisi çalışmalı.
        (await client.PostJsonAsync("/api/auth/login", Credentials())).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostJsonAsync("/api/auth/login", Credentials(password: "yeni-parola-yeterince-uzun")))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Kisa_yeni_parola_422_doner()
    {
        using var client = _factory.CreateCookieClient();

        await client.PostJsonAsync("/api/auth/login", Credentials());

        var response = await client.PostJsonAsync("/api/auth/change-password", new
        {
            currentPassword = ApiFactory.UserPassword,
            newPassword = "kısa",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Email_buyuk_kucuk_harf_ayrimi_yapmaz()
    {
        using var client = _factory.CreateCookieClient();

        var response = await client.PostJsonAsync(
            "/api/auth/login",
            Credentials(email: ApiFactory.UserEmail.ToUpperInvariant()));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
