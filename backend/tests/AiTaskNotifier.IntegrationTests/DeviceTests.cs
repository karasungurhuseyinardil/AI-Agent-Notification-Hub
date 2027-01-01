using System.Net;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Contracts.ApiKeys;
using AiTaskNotifier.Application.Contracts.Devices;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.TestHost;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>Mobil uygulamanın cihaz kaydı ve kendi anahtarını iptal etmesi.</summary>
public sealed class DeviceTests
{
    private const string MemberPassword = "uye-parolasi-yeterince-uzun";

    private static async Task<DeviceResponse> RegisterAsync(HttpClient client, string token = "cihaz-belirteci-1234")
    {
        var response = await client.PostJsonAsync("/api/devices", new { token, name = "Pixel 7", platform = "android" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.ReadAsync<DeviceResponse>();
    }

    private static async Task<List<NotificationChannelResponse>> MobileChannelsAsync(HttpClient client) =>
        [.. (await (await client.GetAsync("/api/notifications/channels")).ReadAsync<List<NotificationChannelResponse>>())
            .Where(channel => channel.Channel == NotificationChannel.MobileApp)];

    [Fact]
    public async Task Ayni_telefon_iki_kez_kaydolunca_tek_kayit_kalir_ve_duraklatma_korunur()
    {
        using var factory = new ApiFactory();
        using var client = await factory.CreateSignedInClientAsync();

        var first = await RegisterAsync(client);

        await client.PutJsonAsync($"/api/notifications/channels/{first.Id}", new
        {
            channel = "MobileApp",
            name = "Benim telefonum",
            isEnabled = false,
        });

        var second = await RegisterAsync(client);

        second.Id.ShouldBe(first.Id);
        second.Name.ShouldBe("Benim telefonum");
        second.IsEnabled.ShouldBeFalse();

        var channel = (await MobileChannelsAsync(client)).ShouldHaveSingleItem();

        // Belirteç bilen herkes o telefona bildirim gönderebilir; yanıtta açık görünmemeli.
        channel.Settings["token"].ShouldBe("****1234");
    }

    [Fact]
    public async Task Telefon_baska_hesaba_gecince_eski_sahibin_kaydi_silinir()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();
        await admin.PostJsonAsync("/api/users", new { email = "telefon@atn.local", password = MemberPassword, role = "Member" });
        using var member = await factory.CreateSignedInClientAsync("telefon@atn.local", MemberPassword);

        await RegisterAsync(admin);
        await RegisterAsync(member);

        (await MobileChannelsAsync(admin)).ShouldBeEmpty();
        (await MobileChannelsAsync(member)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Telefonun_anahtari_bildirim_kaydini_silebilir_ama_gonderemez()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();
        var key = await (await admin.PostJsonAsync("/api/api-keys", new { name = "Mobil", scopes = "TaskRead, TaskWrite" }))
            .ReadAsync<CreatedApiKeyResponse>();
        using var phone = factory.CreateClient();
        phone.DefaultRequestHeaders.Add("X-Api-Key", key.Key);

        // Kayıt yoksa 404 döner; yetki yetmeseydi 403 olurdu.
        (await phone.DeleteAsync($"/api/notifications/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await phone.PostJsonAsync("/api/notifications/test", new { channel = "Ntfy" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Baskasinin_cihazi_silinemez_ve_denenemez()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();
        await admin.PostJsonAsync("/api/users", new { email = "yabanci@atn.local", password = MemberPassword, role = "Member" });
        using var member = await factory.CreateSignedInClientAsync("yabanci@atn.local", MemberPassword);

        var device = await RegisterAsync(admin);

        (await member.DeleteAsync($"/api/devices/{device.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await member.PostAsync($"/api/devices/{device.Id}/test", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await admin.DeleteAsync($"/api/devices/{device.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await MobileChannelsAsync(admin)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Ntfy_kanali_cihaz_uc_noktasindan_silinemez()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var channels = await (await client.GetAsync("/api/notifications/channels"))
            .ReadAsync<List<NotificationChannelResponse>>();

        var ntfy = channels.First(channel => channel.Channel == NotificationChannel.Ntfy);

        (await client.DeleteAsync($"/api/devices/{ntfy.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Firebase_ayarlanmamissa_bildirim_kapali_bildirilir()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var config = await (await client.GetAsync("/api/devices/push-config")).ReadAsync<PushClientConfigResponse>();
        config.Enabled.ShouldBeFalse();

        var device = await RegisterAsync(client);
        var test = await (await client.PostAsync($"/api/devices/{device.Id}/test", null)).ReadAsync<TestProviderResponse>();

        test.IsSuccess.ShouldBeFalse();
        test.Error!.ShouldContain("Firebase");
    }

    [Fact]
    public async Task Dar_yetkili_anahtar_yalnizca_kendini_iptal_edebilir()
    {
        using var factory = new ApiFactory();
        using var admin = await factory.CreateSignedInClientAsync();

        // Mobil uygulamanın girişte istediği yetkilerin aynısı.
        var created = await (await admin.PostJsonAsync("/api/api-keys", new { name = "Mobil", scopes = "TaskRead, TaskWrite" }))
            .ReadAsync<CreatedApiKeyResponse>();

        using var mobile = factory.CreateAuthenticatedClient(created.Key);

        (await mobile.GetAsync("/api/api-keys")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await mobile.DeleteAsync("/api/api-keys/current")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await mobile.GetAsync("/api/tasks")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Oturum çereziyle gelen istekte iptal edilecek bir anahtar yok.
        (await admin.DeleteAsync("/api/api-keys/current")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Gorev_bitince_telefona_gorev_kimligi_gider_ve_silinmis_uygulamanin_kanali_kapanir()
    {
        using var factory = new ApiFactory();
        var phone = new GonePhoneProvider();

        using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Notifications:Dispatcher:Enabled", "true");
            builder.ConfigureAppConfiguration((_, configuration) =>
                Microsoft.Extensions.Configuration.MemoryConfigurationBuilderExtensions.AddInMemoryCollection(
                    configuration,
                    new Dictionary<string, string?>
                    {
                        ["Notifications:Dispatcher:Enabled"] = "true",
                        ["Notifications:Dispatcher:PollIntervalSeconds"] = "1",
                    }));
            builder.ConfigureTestServices(services => services.AddSingleton<INotificationProvider>(phone));
        });

        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.AdminApiKey);

        await RegisterAsync(client);

        var created = await (await client.PostJsonAsync("/api/tasks", new { title = "Derleme" }))
            .ReadAsync<Application.Contracts.Tasks.TaskRunDetailResponse>();
        await client.PostJsonAsync($"/api/tasks/{created.Id}/complete", new { success = true });

        var message = await phone.Received.Task.WaitAsync(TimeSpan.FromSeconds(15));
        message.TaskRunId.ShouldBe(created.Id);

        // Kanal, gönderim sonucu kaydedildikten hemen sonra kapanır.
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (!(await MobileChannelsAsync(client)).Single().IsEnabled)
            {
                return;
            }

            await Task.Delay(100);
        }

        (await MobileChannelsAsync(client)).Single().IsEnabled.ShouldBeFalse();
    }

    /// <summary>Uygulaması kaldırılmış bir telefon gibi davranır.</summary>
    private sealed class GonePhoneProvider : INotificationProvider
    {
        public TaskCompletionSource<NotificationMessage> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public NotificationChannel Channel => NotificationChannel.MobileApp;

        public string DisplayName => "Silinmiş telefon";

        public Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken cancellationToken = default)
        {
            Received.TrySetResult(message);
            return Task.FromResult(NotificationResult.Gone("UNREGISTERED"));
        }
    }
}
