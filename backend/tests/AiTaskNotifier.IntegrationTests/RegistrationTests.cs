using System.Net;
using AiTaskNotifier.Application.Contracts.Auth;
using AiTaskNotifier.Application.Contracts.Users;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Kendi kendine kayıt ve e-posta ile parola sıfırlama akışları.
/// </summary>
/// <remarks>
/// Her test kendi uygulama örneğini açar: hesap oluşturuyor ve parola değiştiriyorlar,
/// paylaşılan bir örnekte bunlar diğer testlerin kimliğini bozardı.
/// </remarks>
public sealed class RegistrationTests
{
    private const string Password = "kayit-parolasi-yeterince-uzun";

    private static object Registration(string email, string? password = null) => new
    {
        email,
        password = password ?? Password,
    };

    [Fact]
    public async Task Kayit_hesap_acar_ve_oturumu_baslatir()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        var response = await client.PostJsonAsync("/api/auth/register", Registration("yeni1@atn.local"));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var user = await response.ReadAsync<CurrentUserResponse>();
        user.Email.ShouldBe("yeni1@atn.local");

        // Ad verilmedi; e-postanın kullanıcı adı kısmından üretilmeli.
        user.DisplayName.ShouldBe("yeni1");

        // Kayıt sonrası ayrıca giriş yapmaya gerek kalmamalı.
        (await client.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Kayit_olan_hesap_yonetici_olamaz()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        var user = await (await client.PostJsonAsync("/api/auth/register", Registration("yeni2@atn.local")))
            .ReadAsync<CurrentUserResponse>();

        user.Role.ShouldBe(UserRole.Member);

        // Kullanıcı yönetimi kapalı kalmalı.
        (await client.GetAsync("/api/users")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Yönetici listesinde de Member görünmeli.
        using var admin = await factory.CreateSignedInClientAsync();
        var users = await (await admin.GetAsync("/api/users")).ReadAsync<IReadOnlyList<UserResponse>>();

        users.First(item => item.Email == "yeni2@atn.local").Role.ShouldBe(UserRole.Member);
    }

    [Fact]
    public async Task Ayni_eposta_ile_ikinci_kayit_reddedilir()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        await client.PostJsonAsync("/api/auth/register", Registration("yeni3@atn.local"));

        var response = await client.PostJsonAsync("/api/auth/register", Registration("YENI3@atn.local"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Kisa_parola_ile_kayit_422_doner()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        var response = await client.PostJsonAsync("/api/auth/register", Registration("yeni4@atn.local", "kısa"));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Durum_kayit_ve_sifirlama_bayraklarini_bildirir()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        var status = await (await client.GetAsync("/api/auth/status")).ReadAsync<AuthStatusResponse>();

        status.LoginRequired.ShouldBeTrue();
        status.RegistrationEnabled.ShouldBeTrue();
        status.PasswordResetEnabled.ShouldBeTrue();
    }

    [Fact]
    public async Task Sifirlama_baglantisi_parolayi_degistirir()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        await client.PostJsonAsync("/api/auth/register", Registration("sifirla1@atn.local"));
        await client.PostAsync("/api/auth/logout", content: null);

        (await client.PostJsonAsync("/api/auth/forgot-password", new { email = "sifirla1@atn.local" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var token = factory.PasswordResets.LastTokenFor("sifirla1@atn.local");

        (await client.PostJsonAsync("/api/auth/reset-password", new
        {
            token,
            newPassword = "yepyeni-parola-yeterince-uzun",
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Eski parola artık geçmemeli, yenisi geçmeli.
        (await client.PostJsonAsync("/api/auth/login", Registration("sifirla1@atn.local")))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await client.PostJsonAsync("/api/auth/login", new
        {
            email = "sifirla1@atn.local",
            password = "yepyeni-parola-yeterince-uzun",
        })).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Sifirlama_belirteci_yalnizca_bir_kez_calisir()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        await client.PostJsonAsync("/api/auth/register", Registration("sifirla2@atn.local"));
        await client.PostJsonAsync("/api/auth/forgot-password", new { email = "sifirla2@atn.local" });

        var token = factory.PasswordResets.LastTokenFor("sifirla2@atn.local");
        var payload = new { token, newPassword = "birinci-yeni-parola-uzun" };

        (await client.PostJsonAsync("/api/auth/reset-password", payload)).StatusCode
            .ShouldBe(HttpStatusCode.NoContent);

        (await client.PostJsonAsync("/api/auth/reset-password", payload)).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Yeni_baglanti_istemek_oncekini_gecersiz_kilar()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        await client.PostJsonAsync("/api/auth/register", Registration("sifirla3@atn.local"));

        await client.PostJsonAsync("/api/auth/forgot-password", new { email = "sifirla3@atn.local" });
        var first = factory.PasswordResets.LastTokenFor("sifirla3@atn.local");

        await client.PostJsonAsync("/api/auth/forgot-password", new { email = "sifirla3@atn.local" });
        var second = factory.PasswordResets.LastTokenFor("sifirla3@atn.local");

        second.ShouldNotBe(first);

        // Eski bağlantıya erişen biri, yenisi istendikten sonra parolayı değiştirememeli.
        (await client.PostJsonAsync("/api/auth/reset-password", new
        {
            token = first,
            newPassword = "eski-baglanti-parolasi-uzun",
        })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await client.PostJsonAsync("/api/auth/reset-password", new
        {
            token = second,
            newPassword = "yeni-baglanti-parolasi-uzun",
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Bilinmeyen_adres_ayni_cevabi_alir_ve_eposta_gitmez()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        var response = await client.PostJsonAsync("/api/auth/forgot-password", new { email = "yok@atn.local" });

        // Kayıtlı adresleri taramaya izin verecek bir fark olmamalı.
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        factory.PasswordResets.SentCount.ShouldBe(0);
    }

    [Fact]
    public async Task Uydurma_belirtec_reddedilir()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateCookieClient();

        var response = await client.PostJsonAsync("/api/auth/reset-password", new
        {
            token = "boyle-bir-belirtec-yok",
            newPassword = "gecerli-uzunlukta-parola",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
