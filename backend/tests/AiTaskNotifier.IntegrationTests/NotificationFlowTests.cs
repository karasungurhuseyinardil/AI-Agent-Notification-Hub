using System.Net;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Bildirim outbox'ının ve sağlayıcı testinin uçtan uca davranışı.
/// Dağıtıcı kapalı olduğu için kayıtlar <c>Pending</c> kalır; bu, "istek yolunda gönderim
/// yapılmıyor" davranışının kanıtıdır.
/// </summary>
public sealed class NotificationFlowTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public NotificationFlowTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    private async Task<TaskRunDetailResponse> CreateTaskAsync(object payload) =>
        await (await _client.PostJsonAsync("/api/tasks", payload)).ReadAsync<TaskRunDetailResponse>();

    private async Task<IReadOnlyList<NotificationResponse>> NotificationsForAsync(Guid taskId) =>
        (await (await _client.GetAsync($"/api/notifications?taskRunId={taskId}"))
            .ReadAsync<PagedResult<NotificationResponse>>()).Items;

    [Fact]
    public async Task Ara_durum_bildirim_uretmez()
    {
        var task = await CreateTaskAsync(new { title = "Build" });

        await _client.PostJsonAsync($"/api/tasks/{task.Id}/status", new { status = "tests_running" });

        (await NotificationsForAsync(task.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Terminal_durum_bildirimi_kuyruga_alir()
    {
        var task = await CreateTaskAsync(new { title = "Build", project = "Cosmalyze", branch = "main" });

        await _client.PostJsonAsync(
            $"/api/tasks/{task.Id}/complete",
            new { success = true, changedFileCount = 12, testsPassed = 38, testsTotal = 38 });

        var notifications = await NotificationsForAsync(task.Id);

        notifications.Count.ShouldBe(1);
        notifications[0].Channel.ShouldBe(NotificationChannel.Ntfy);
        notifications[0].Status.ShouldBe(NotificationDeliveryStatus.Pending);
        notifications[0].Title.ShouldBe("🟢 Cosmalyze · Build");
        notifications[0].Body.ShouldContain("Test 38/38");

        // Bildirime dokununca panelde görevin ayrıntısı açılmalı.
        notifications[0].ClickUrl.ShouldBe($"{ApiFactory.PanelBaseUrl}/tasks/{task.Id}");
    }

    [Fact]
    public async Task Acilis_bildirimi_sahipli_kurulumda_da_gider()
    {
        // Sahip damgası SaveChanges'te basılıyor ama açılış bildirimi kayıt yazılmadan önce
        // kuyruğa alınıyor. Görevin sahibi o an boş kalırsa kanal araması sahipsiz kanalları
        // arar, kullanıcının kendi kanalı hiç eşleşmez ve bildirim sessizce kaybolur.
        var task = await CreateTaskAsync(new { title = "Kuyruğa alındı", notify = true });

        var notification = (await NotificationsForAsync(task.Id)).ShouldHaveSingleItem();

        notification.Title.ShouldBe("🔵 Kuyruğa alındı");
        notification.Priority.ShouldBe(NotificationPriority.Low);
    }

    [Fact]
    public async Task Hatali_gorev_yuksek_oncelikli_bildirim_uretir()
    {
        var task = await CreateTaskAsync(new { title = "Build", project = "Cosmalyze", priority = "Low" });

        await _client.PostJsonAsync($"/api/tasks/{task.Id}/complete", new
        {
            success = false,
            errorMessage = "NullReferenceException",
            errorFile = "CustomerService.cs",
            errorLine = 284,
        });

        var notification = (await NotificationsForAsync(task.Id)).ShouldHaveSingleItem();

        notification.Priority.ShouldBe(NotificationPriority.High);
        notification.Title.ShouldStartWith("🔴");
        notification.Body.ShouldContain("CustomerService.cs:284");
        notification.Body.ShouldContain("NullReferenceException");
    }

    [Fact]
    public async Task Notify_false_bildirimi_engeller()
    {
        var task = await CreateTaskAsync(new { title = "Build" });

        await _client.PostJsonAsync($"/api/tasks/{task.Id}/complete", new { success = true, notify = false });

        (await NotificationsForAsync(task.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Notify_true_ara_durumda_da_bildirim_gonderir()
    {
        var task = await CreateTaskAsync(new { title = "Build" });

        await _client.PostJsonAsync(
            $"/api/tasks/{task.Id}/status",
            new { status = "Waiting", message = "onay bekleniyor", notify = true });

        (await NotificationsForAsync(task.Id)).ShouldHaveSingleItem();
    }

    /// <summary>
    /// Kayıt outbox'ta kalırsa dağıtıcı onu yine gönderir ve telefona artık var olmayan
    /// bir görevin bildirimi düşer. Bu yüzden filtreli sorgu yetmez: kaydın gerçekten
    /// gittiği, kimliği üzerinden tüm liste taranarak doğrulanır.
    /// </summary>
    [Fact]
    public async Task Gorev_silinince_bildirim_kayitlari_da_silinir()
    {
        var task = await CreateTaskAsync(new { title = "Silinecek", project = "Cosmalyze" });

        await _client.PostJsonAsync($"/api/tasks/{task.Id}/complete", new { success = true });

        var queued = (await NotificationsForAsync(task.Id)).ShouldHaveSingleItem();
        queued.Status.ShouldBe(NotificationDeliveryStatus.Pending);

        var response = await _client.DeleteAsync($"/api/tasks/{task.Id}");
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var all = (await (await _client.GetAsync("/api/notifications?pageSize=200"))
            .ReadAsync<PagedResult<NotificationResponse>>()).Items;

        all.ShouldNotContain(record => record.Id == queued.Id);
    }

    [Fact]
    public async Task Saglayici_testi_kuyrugu_atlar_ve_dogrudan_gonderir()
    {
        _factory.Notifications.Clear();

        var response = await _client.PostJsonAsync(
            "/api/notifications/test",
            new { channel = "Ntfy", message = "kanal testi" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var result = await response.ReadAsync<TestProviderResponse>();
        result.IsSuccess.ShouldBeTrue();
        result.Error.ShouldBeNull();

        _factory.Notifications.Sent.ShouldContain(message => message.Body == "kanal testi");
    }

    [Fact]
    public async Task Serbest_bildirim_202_doner()
    {
        var response = await _client.PostJsonAsync("/api/notifications", new
        {
            title = "Dikkat",
            body = "Migration onayı bekliyor",
            channel = "Ntfy",
            priority = "High",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await response.ReadAsync<IReadOnlyList<NotificationResponse>>()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Gecersiz_clickUrl_422_doner()
    {
        var response = await _client.PostJsonAsync("/api/notifications", new
        {
            title = "Dikkat",
            body = "gövde",
            clickUrl = "bu-bir-adres-degil",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Kayitli_saglayicilar_listelenir()
    {
        var channels = await (await _client.GetAsync("/api/notifications/providers"))
            .ReadAsync<IReadOnlyList<NotificationChannel>>();

        channels.ShouldContain(NotificationChannel.Ntfy);
    }

    [Fact]
    public async Task Varsayilan_ntfy_kanali_acilista_olusturulur()
    {
        var channels = await (await _client.GetAsync("/api/notifications/channels"))
            .ReadAsync<IReadOnlyList<NotificationChannelResponse>>();

        var ntfy = channels.ShouldHaveSingleItem();
        ntfy.Channel.ShouldBe(NotificationChannel.Ntfy);
        ntfy.IsEnabled.ShouldBeTrue();
        ntfy.IsProviderRegistered.ShouldBeTrue();
        ntfy.Settings["topic"].ShouldBe("integration-test");
    }

    /// <summary>
    /// Kanal pasifken hiçbir yol gönderim yapmamalı. Test gönderimi kuyruğu atlayıp
    /// doğrudan sağlayıcıyı çağırdığı için dağıtıcının "kanal devre dışı" kontrolüne
    /// hiç uğramıyor; kontrolü kendi başına yapması gerekiyor.
    /// </summary>
    [Fact]
    public async Task Pasif_kanala_test_gonderimi_yapilmaz()
    {
        // Kendi örneği: kanalı pasife almak sınıftaki diğer testlerin gönderimini bozardı.
        using var factory = new ApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var channels = await (await client.GetAsync("/api/notifications/channels"))
            .ReadAsync<IReadOnlyList<NotificationChannelResponse>>();

        var ntfy = channels.ShouldHaveSingleItem();

        await client.PutJsonAsync($"/api/notifications/channels/{ntfy.Id}", new
        {
            channel = "Ntfy",
            name = ntfy.Name,
            isEnabled = false,
        });

        factory.Notifications.Clear();

        var response = await client.PostJsonAsync(
            "/api/notifications/test",
            new { channel = "Ntfy", message = "pasif kanal testi" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        factory.Notifications.Sent.ShouldBeEmpty();

        // Yeniden etkinleştirilince yol tekrar açılmalı.
        await client.PutJsonAsync($"/api/notifications/channels/{ntfy.Id}", new
        {
            channel = "Ntfy",
            name = ntfy.Name,
            isEnabled = true,
        });

        (await client.PostJsonAsync("/api/notifications/test", new { channel = "Ntfy", message = "tekrar" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>
    /// Pasif kanal görev bittiğinde de kuyruğa girmemeli; bu yol kanal listesini
    /// <c>IsEnabled</c> ile süzüyor ama testi olmadan sessizce bozulabilir.
    /// </summary>
    [Fact]
    public async Task Pasif_kanal_gorev_bitiminde_kuyruga_girmez()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var channels = await (await client.GetAsync("/api/notifications/channels"))
            .ReadAsync<IReadOnlyList<NotificationChannelResponse>>();

        var ntfy = channels.ShouldHaveSingleItem();

        await client.PutJsonAsync($"/api/notifications/channels/{ntfy.Id}", new
        {
            channel = "Ntfy",
            name = ntfy.Name,
            isEnabled = false,
        });

        var task = await (await client.PostJsonAsync("/api/tasks", new { title = "Pasif kanal" }))
            .ReadAsync<TaskRunDetailResponse>();

        await client.PostJsonAsync($"/api/tasks/{task.Id}/complete", new { success = true });

        var notifications = (await (await client.GetAsync($"/api/notifications?taskRunId={task.Id}"))
            .ReadAsync<PagedResult<NotificationResponse>>()).Items;

        notifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task Kanal_guncellemede_bos_tetikleyici_listesi_varsayilana_dondurur()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var created = await (await client.PostJsonAsync("/api/notifications/channels", new
        {
            channel = "Ntfy",
            name = "Tetikleyici testi",
            isEnabled = true,
            settings = new Dictionary<string, string> { ["topic"] = "test-topic", ["token"] = "tk_super_secret_1234" },
            triggerStatuses = new[] { "Waiting" },
        })).ReadAsync<NotificationChannelResponse>();

        created.TriggerStatuses.ShouldBe([TaskRunStatus.Waiting]);

        // Boş liste gönderilince tetikleyiciler temizlenmeli ve maskeli sır geri gelince gerçek sır korunmalı.
        var updated = await (await client.PutJsonAsync($"/api/notifications/channels/{created.Id}", new
        {
            channel = "Ntfy",
            name = "Tetikleyici testi",
            isEnabled = true,
            settings = new Dictionary<string, string> { ["topic"] = "test-topic", ["token"] = "****1234" },
            triggerStatuses = Array.Empty<string>(),
        })).ReadAsync<NotificationChannelResponse>();

        updated.TriggerStatuses.ShouldBeEmpty();
        updated.Settings["token"].ShouldBe("****1234");
    }

    [Fact]
    public async Task Var_olmayan_goreve_bagli_serbest_bildirim_404_doner()
    {
        var response = await _client.PostJsonAsync("/api/notifications", new
        {
            title = "Dikkat",
            body = "Gövde",
            taskRunId = Guid.NewGuid(),
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
