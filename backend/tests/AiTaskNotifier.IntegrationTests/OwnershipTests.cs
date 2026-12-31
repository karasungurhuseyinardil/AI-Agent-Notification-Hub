using System.Net;
using AiTaskNotifier.Application.Contracts.ApiKeys;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Application.Contracts.Users;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Veri yalıtımı: bir kullanıcının görevleri, anahtarları ve bildirim kanalları başka
/// kullanıcıya hiçbir yoldan görünmez.
/// </summary>
/// <remarks>
/// Her test kendi uygulama örneğini açar. Testler kullanıcı oluşturuyor ve hesap pasife
/// alıyor; paylaşılan bir örnekte bu değişiklikler diğer testlerin kimliğini bozardı ve
/// sıraya bağlı kırılgan testler ortaya çıkardı.
/// </remarks>
public sealed class OwnershipTests
{
    private const string MemberPassword = "uye-parolasi-yeterince-uzun";

    private static async Task<UserResponse> CreateUserAsync(
        HttpClient adminClient,
        string email,
        UserRole role = UserRole.Member)
    {
        var response = await adminClient.PostJsonAsync("/api/users", new
        {
            email,
            password = MemberPassword,
            role,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await response.ReadAsync<UserResponse>();
    }

    [Fact]
    public async Task Kullanici_baskasinin_gorevlerini_ne_listede_ne_de_kimlikle_gorur()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        await CreateUserAsync(admin, "uye1@atn.local");
        using var member = await factory.CreateSignedInClientAsync("uye1@atn.local", MemberPassword);

        var created = await admin.PostJsonAsync("/api/tasks", new { title = "Yöneticinin görevi" });
        var task = await created.ReadAsync<TaskRunDetailResponse>();

        var memberTasks = await (await member.GetAsync("/api/tasks")).ReadAsync<PagedResult<TaskRunSummaryResponse>>();
        memberTasks.Items.ShouldBeEmpty();

        // Kimliği tahmin etmek de işe yaramamalı: filtre listeyi süzmekle kalmıyor,
        // tekil erişimi de kapatıyor.
        (await member.GetAsync($"/api/tasks/{task.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var adminTasks = await (await admin.GetAsync("/api/tasks")).ReadAsync<PagedResult<TaskRunSummaryResponse>>();
        adminTasks.Items.ShouldContain(item => item.Id == task.Id);
    }

    [Fact]
    public async Task Api_anahtariyla_acilan_gorev_anahtarin_sahibine_yazilir()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        await CreateUserAsync(admin, "uye2@atn.local");
        using var member = await factory.CreateSignedInClientAsync("uye2@atn.local", MemberPassword);

        // Bootstrap anahtarı ilk kullanıcıya, yani yöneticiye ait.
        using var agent = factory.CreateAuthenticatedClient();
        var task = await (await agent.PostJsonAsync("/api/tasks", new { title = "Agent görevi" }))
            .ReadAsync<TaskRunDetailResponse>();

        var adminTasks = await (await admin.GetAsync("/api/tasks")).ReadAsync<PagedResult<TaskRunSummaryResponse>>();
        adminTasks.Items.ShouldContain(item => item.Id == task.Id);

        var memberTasks = await (await member.GetAsync("/api/tasks")).ReadAsync<PagedResult<TaskRunSummaryResponse>>();
        memberTasks.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Ayni_externalId_iki_kullanicida_ayri_gorev_acar()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        await CreateUserAsync(admin, "uye3@atn.local");
        using var member = await factory.CreateSignedInClientAsync("uye3@atn.local", MemberPassword);

        const string ExternalId = "claude-ayni-oturum";

        var first = await (await admin.PostJsonAsync("/api/tasks", new { title = "Bir", externalId = ExternalId }))
            .ReadAsync<TaskRunDetailResponse>();

        var second = await (await member.PostJsonAsync("/api/tasks", new { title = "İki", externalId = ExternalId }))
            .ReadAsync<TaskRunDetailResponse>();

        // Idempotency kullanıcı içinde geçerli; iki kullanıcı aynı dış kimliği
        // üretirse biri diğerinin görevini devralmamalı.
        second.Id.ShouldNotBe(first.Id);
        second.Title.ShouldBe("İki");
    }

    [Fact]
    public async Task Bildirim_kanallari_ve_anahtarlar_kullaniciya_ozeldir()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        await CreateUserAsync(admin, "uye4@atn.local");
        using var member = await factory.CreateSignedInClientAsync("uye4@atn.local", MemberPassword);

        var adminChannels = await (await admin.GetAsync("/api/notifications/channels"))
            .ReadAsync<IReadOnlyList<NotificationChannelResponse>>();

        // Açılışta üretilen ntfy kanalı ilk kullanıcıya ait.
        adminChannels.ShouldNotBeEmpty();

        var memberChannels = await (await member.GetAsync("/api/notifications/channels"))
            .ReadAsync<IReadOnlyList<NotificationChannelResponse>>();

        memberChannels.ShouldBeEmpty();

        var adminKeys = await (await admin.GetAsync("/api/api-keys")).ReadAsync<IReadOnlyList<ApiKeyResponse>>();
        adminKeys.ShouldNotBeEmpty();

        var memberKeys = await (await member.GetAsync("/api/api-keys")).ReadAsync<IReadOnlyList<ApiKeyResponse>>();
        memberKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Pasife_alinan_hesabin_api_anahtari_reddedilir()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        var member = await CreateUserAsync(admin, "uye5@atn.local");
        using var memberSession = await factory.CreateSignedInClientAsync("uye5@atn.local", MemberPassword);

        var key = await (await memberSession.PostJsonAsync("/api/api-keys", new { name = "Üyenin agent'ı" }))
            .ReadAsync<CreatedApiKeyResponse>();

        using var agent = factory.CreateAuthenticatedClient(key.Key);
        (await agent.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await admin.PatchJsonAsync($"/api/users/{member.Id}", new { isActive = false })).StatusCode
            .ShouldBe(HttpStatusCode.OK);

        // Hesabı kapatmak yalnızca panel girişini değil, o hesabın agent'larını da durdurur.
        (await agent.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await memberSession.GetAsync("/api/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Uye_rolu_kullanici_yonetimine_erisemez()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        await CreateUserAsync(admin, "uye6@atn.local");
        using var member = await factory.CreateSignedInClientAsync("uye6@atn.local", MemberPassword);

        (await member.GetAsync("/api/users")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await member.PostJsonAsync("/api/users", new
        {
            email = "kendi-actigim@atn.local",
            password = MemberPassword,
            role = UserRole.Admin,
        })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Api_anahtari_kullanici_yonetimini_acamaz()
    {
        using var factory = new ApiFactory();
        using var agent = factory.CreateAuthenticatedClient();

        // Anahtar yönetici kapsamına sahip ama oturum değil: sızan bir anahtarla
        // hesap açılamamalı.
        (await agent.GetAsync("/api/users")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Yonetici_kendi_erisimini_elinden_alamaz()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        var me = await (await admin.GetAsync("/api/users")).ReadAsync<IReadOnlyList<UserResponse>>();
        var self = me.First(user => user.Email == ApiFactory.UserEmail);

        (await admin.PatchJsonAsync($"/api/users/{self.Id}", new { isActive = false })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);

        (await admin.PatchJsonAsync($"/api/users/{self.Id}", new { role = UserRole.Member })).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Ayni_eposta_ile_ikinci_hesap_acilamaz()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        await CreateUserAsync(admin, "uye7@atn.local");

        var response = await admin.PostJsonAsync("/api/users", new
        {
            email = "UYE7@atn.local",
            password = MemberPassword,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Uye_ve_uyeye_ait_anahtar_yedeklere_erisemez()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        await CreateUserAsync(admin, "uye-yedek@atn.local");
        using var member = await factory.CreateSignedInClientAsync("uye-yedek@atn.local", MemberPassword);

        (await member.GetAsync("/api/backups")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PostJsonAsync("/api/backups", new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Üyenin Admin kapsamıyla açtığı API anahtarı da tam veritabanı yedeğini çekememeli.
        var key = await (await member.PostJsonAsync(
                "/api/api-keys",
                new { name = "uye-admin-key", scopes = "Admin" }))
            .ReadAsync<CreatedApiKeyResponse>();

        using var memberAdminKey = factory.CreateAuthenticatedClient(key.Key);
        (await memberAdminKey.GetAsync("/api/backups")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await memberAdminKey.PostJsonAsync("/api/backups", new { })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Yönetici erişmeye devam etmeli.
        (await admin.GetAsync("/api/backups")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Pasife_alinan_ya_da_parolasi_degisen_hesabin_oturumu_tum_uclarda_duser()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        var member = await CreateUserAsync(admin, "uye-oturum@atn.local");
        using var memberSession = await factory.CreateSignedInClientAsync("uye-oturum@atn.local", MemberPassword);

        (await memberSession.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Yönetici parolayı sıfırlayınca mevcut oturum çerezi tüm uçlarda düşmeli.
        (await admin.PostJsonAsync(
            $"/api/users/{member.Id}/password",
            new { newPassword = "yeni-uye-parolasi-12345" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await memberSession.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Yeni parolayla giriş yapıp hesabı pasife alınca yine tüm uçlarda düşmeli.
        using var memberSession2 = await factory.CreateSignedInClientAsync(
            "uye-oturum@atn.local",
            "yeni-uye-parolasi-12345");

        (await memberSession2.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PatchJsonAsync($"/api/users/{member.Id}", new { isActive = false })).StatusCode
            .ShouldBe(HttpStatusCode.OK);

        (await memberSession2.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Serbest_bildirim_baskasinin_gorevine_baglanamaz()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        await CreateUserAsync(admin, "uye-notif@atn.local");
        using var member = await factory.CreateSignedInClientAsync("uye-notif@atn.local", MemberPassword);

        var adminTask = await (await admin.PostJsonAsync("/api/tasks", new { title = "Gizli görev" }))
            .ReadAsync<TaskRunDetailResponse>();

        var response = await member.PostJsonAsync("/api/notifications", new
        {
            title = "Deneme",
            body = "Gövde",
            taskRunId = adminTask.Id,
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
