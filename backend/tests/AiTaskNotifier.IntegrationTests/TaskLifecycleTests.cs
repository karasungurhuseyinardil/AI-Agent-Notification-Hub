using System.Net;
using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Görev yaşam döngüsünün uçtan uca davranışı: gerçek HTTP boru hattı, gerçek SQLite.
/// </summary>
public sealed class TaskLifecycleTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public TaskLifecycleTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    private async Task<TaskRunDetailResponse> CreateTaskAsync(object? payload = null)
    {
        var response = await _client.PostJsonAsync(
            "/api/tasks",
            payload ?? new { title = "Build", project = "AcmeStore", branch = "main" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await response.ReadAsync<TaskRunDetailResponse>();
    }

    [Fact]
    public async Task Yapistirilan_sir_hicbir_alanda_saklanmaz()
    {
        const string Secret = "gh" + "p_" + "aB3dE5fG7hJ9kL1mN3pQ5rS7tU9vW1xY";

        var task = await CreateTaskAsync(new
        {
            title = $"{Secret} ile gir",
            description = $"belirteç {Secret}",
            metadata = new { repositoryUrl = $"https://u:{Secret}@github.com/acme/store" },
        });
        await _client.PostJsonAsync($"/api/tasks/{task.Id}/logs", new { message = $"günlük {Secret}" });
        await _client.PostJsonAsync($"/api/tasks/{task.Id}/status", new { status = "Waiting", message = Secret });
        await _client.PostJsonAsync(
            $"/api/tasks/{task.Id}/complete",
            new { success = false, summary = Secret, errorMessage = $"hata {Secret}" });

        var detail = await _client.GetStringAsync($"/api/tasks/{task.Id}");
        var logs = await _client.GetStringAsync($"/api/tasks/{task.Id}/logs");

        detail.ShouldContain("[gizlendi] ile gir");
        detail.ShouldNotContain(Secret);
        logs.ShouldContain("günlük [gizlendi]");
        logs.ShouldNotContain(Secret);
    }

    [Fact]
    public async Task Gorev_olusturulur_ve_varsayilan_olarak_calisiyor_durumunda_baslar()
    {
        var task = await CreateTaskAsync();

        task.Status.ShouldBe(TaskRunStatus.Running);
        task.IsTerminal.ShouldBeFalse();
        task.Project.ShouldBe("AcmeStore");
        task.StatusHistory.Count.ShouldBe(1);
        task.StatusHistory[0].FromStatus.ShouldBe(TaskRunStatus.Pending);
        task.StatusHistory[0].ToStatus.ShouldBe(TaskRunStatus.Running);
    }

    [Fact]
    public async Task Gec_ulasan_olaylar_gerceklestikleri_zamanla_yazilir()
    {
        var startedAt = DateTimeOffset.UtcNow.AddHours(-3);
        var task = await CreateTaskAsync(new { title = "Çevrimdışı", occurredAt = startedAt });
        task.StartedAt.ShouldBe(startedAt, TimeSpan.FromMilliseconds(1));

        var completed = await (await _client.PostJsonAsync(
                $"/api/tasks/{task.Id}/complete",
                new { success = true, occurredAt = startedAt.AddMinutes(4) }))
            .ReadAsync<TaskRunDetailResponse>();

        completed.DurationMs.ShouldNotBeNull().ShouldBeInRange(239_990, 240_010);
    }

    [Fact]
    public async Task Olay_zamani_gorevin_baslangicindan_once_olamaz()
    {
        var task = await CreateTaskAsync();

        var completed = await (await _client.PostJsonAsync(
                $"/api/tasks/{task.Id}/complete",
                new { success = true, occurredAt = DateTimeOffset.UtcNow.AddHours(-1) }))
            .ReadAsync<TaskRunDetailResponse>();

        completed.DurationMs.ShouldBe(0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-24 * 8)]
    public async Task Gelecekteki_ya_da_cok_eski_olay_zamani_422_doner(int hours)
    {
        var response = await _client.PostJsonAsync(
            "/api/tasks",
            new { title = "Saat hatası", occurredAt = DateTimeOffset.UtcNow.AddHours(hours) });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Ayni_externalId_ikinci_kez_gorev_acmaz()
    {
        var externalId = $"idem-{Guid.NewGuid():N}";

        var first = await CreateTaskAsync(new { title = "İlk", externalId });
        var second = await CreateTaskAsync(new { title = "İkinci", externalId });

        second.Id.ShouldBe(first.Id);
        second.Title.ShouldBe("İlk");
    }

    /// <summary>
    /// Hook, API kapalıyken kuyruğa aldığı görevin kimliğini bilmez; kuyruk boşaldıktan
    /// sonra görevi yalnızca externalId'den bulabilmeli.
    /// </summary>
    [Fact]
    public async Task ExternalId_filtresi_gorevi_bulur()
    {
        var externalId = $"claude-{Guid.NewGuid():N}";
        var created = await CreateTaskAsync(new { title = "Kuyruktan gelen", externalId });

        var found = await (await _client.GetAsync($"/api/tasks?externalId={externalId}&pageSize=1"))
            .ReadAsync<PagedResult<TaskRunSummaryResponse>>();

        found.Items.ShouldHaveSingleItem().Id.ShouldBe(created.Id);

        var missing = await (await _client.GetAsync($"/api/tasks?externalId=yok-{Guid.NewGuid():N}"))
            .ReadAsync<PagedResult<TaskRunSummaryResponse>>();

        missing.Items.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("tests_running")]
    [InlineData("TestsRunning")]
    [InlineData("TESTS RUNNING")]
    public async Task Durum_adi_ayirici_ve_harf_buyuklugu_toleransli_cozulur(string status)
    {
        var task = await CreateTaskAsync();

        var response = await _client.PostJsonAsync($"/api/tasks/{task.Id}/status", new { status });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadAsync<TaskRunDetailResponse>()).Status.ShouldBe(TaskRunStatus.TestsRunning);
    }

    [Fact]
    public async Task Tam_akis_sure_ve_gecmis_uretir()
    {
        var task = await CreateTaskAsync();

        await _client.PostJsonAsync($"/api/tasks/{task.Id}/status", new { status = "BuildRunning" });
        await _client.PostJsonAsync($"/api/tasks/{task.Id}/status", new { status = "tests_running" });

        var completed = await (await _client.PostJsonAsync(
            $"/api/tasks/{task.Id}/complete",
            new { success = true, changedFileCount = 12, testsPassed = 38, testsTotal = 38 }))
            .ReadAsync<TaskRunDetailResponse>();

        completed.Status.ShouldBe(TaskRunStatus.Succeeded);
        completed.IsTerminal.ShouldBeTrue();
        completed.CompletedAt.ShouldNotBeNull();
        completed.DurationMs.ShouldNotBeNull();
        completed.ChangedFileCount.ShouldBe(12);
        completed.StatusHistory.Count.ShouldBe(4);
        completed.StatusHistory[^1].ToStatus.ShouldBe(TaskRunStatus.Succeeded);
    }

    [Fact]
    public async Task Terminal_durumdan_cikis_409_doner()
    {
        var task = await CreateTaskAsync();
        await _client.PostJsonAsync($"/api/tasks/{task.Id}/complete", new { success = true });

        var response = await _client.PostJsonAsync($"/api/tasks/{task.Id}/status", new { status = "Running" });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain("geçiş yapılamaz");
    }

    [Fact]
    public async Task Cozulemeyen_durum_adi_400_doner()
    {
        var task = await CreateTaskAsync();

        var response = await _client.PostJsonAsync($"/api/tasks/{task.Id}/status", new { status = "uçtu-gitti" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Bos_baslik_422_ve_alan_bazli_hata_doner()
    {
        var response = await _client.PostJsonAsync("/api/tasks", new { title = "" });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Title");
    }

    [Fact]
    public async Task Bilinmeyen_gorev_404_doner()
    {
        var response = await _client.GetAsync($"/api/tasks/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Log_eklenir_ve_okunur()
    {
        var task = await CreateTaskAsync();

        var created = await _client.PostJsonAsync(
            $"/api/tasks/{task.Id}/logs",
            new { message = "dotnet build tamamlandı", level = "Warning", source = "dotnet" });

        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        var logs = await (await _client.GetAsync($"/api/tasks/{task.Id}/logs"))
            .ReadAsync<IReadOnlyList<TaskLogResponse>>();

        logs.Count.ShouldBe(1);
        logs[0].Message.ShouldBe("dotnet build tamamlandı");
        logs[0].Level.ShouldBe(TaskLogLevel.Warning);
        logs[0].Source.ShouldBe("dotnet");
    }

    [Fact]
    public async Task Durum_mesaji_ayni_zamanda_log_satiri_olarak_yazilir()
    {
        var task = await CreateTaskAsync();

        await _client.PostJsonAsync(
            $"/api/tasks/{task.Id}/status",
            new { status = "Waiting", message = "onay bekleniyor" });

        var logs = await (await _client.GetAsync($"/api/tasks/{task.Id}/logs"))
            .ReadAsync<IReadOnlyList<TaskLogResponse>>();

        logs.ShouldContain(log => log.Message == "onay bekleniyor" && log.Source == "status");
    }

    [Fact]
    public async Task Liste_filtre_ve_sayfalama_uygular()
    {
        var marker = $"filtre-{Guid.NewGuid():N}";
        await CreateTaskAsync(new { title = marker, project = marker });
        await CreateTaskAsync(new { title = marker, project = marker });

        var page = await (await _client.GetAsync($"/api/tasks?project={marker}&pageSize=1&page=1"))
            .ReadAsync<PagedResult<TaskRunSummaryResponse>>();

        page.TotalCount.ShouldBe(2);
        page.Items.Count.ShouldBe(1);
        page.TotalPages.ShouldBe(2);
        page.HasNextPage.ShouldBeTrue();
        page.HasPreviousPage.ShouldBeFalse();
    }

    [Fact]
    public async Task Iptal_edilen_gorev_terminal_olur()
    {
        var task = await CreateTaskAsync();

        var cancelled = await (await _client.PostJsonAsync(
            $"/api/tasks/{task.Id}/cancel",
            new { reason = "kullanıcı durdurdu" }))
            .ReadAsync<TaskRunDetailResponse>();

        cancelled.Status.ShouldBe(TaskRunStatus.Cancelled);
        cancelled.IsTerminal.ShouldBeTrue();
        cancelled.Summary.ShouldBe("kullanıcı durdurdu");
    }

    [Fact]
    public async Task Patch_yalnizca_gonderilen_alanlari_degistirir()
    {
        var task = await CreateTaskAsync(new { title = "Özgün", project = "AcmeStore", branch = "main" });

        var updated = await (await _client.PatchAsync(
            $"/api/tasks/{task.Id}",
            System.Net.Http.Json.JsonContent.Create(
                new { changedFileCount = 7 },
                options: TestJson.Json)))
            .ReadAsync<TaskRunDetailResponse>();

        updated.ChangedFileCount.ShouldBe(7);
        updated.Title.ShouldBe("Özgün");
        updated.Branch.ShouldBe("main");
    }

    [Fact]
    public async Task Anahtarsiz_istek_401_doner()
    {
        using var anonymous = _factory.CreateClient();

        var response = await anonymous.PostJsonAsync("/api/tasks", new { title = "x" });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
