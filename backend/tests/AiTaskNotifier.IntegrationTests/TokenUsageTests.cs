using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Token tüketiminin uçtan uca doğruluğu: istekte bildirilen sayılar kaydediliyor mu,
/// gün/hafta toplamları SQLite'a çevrilebiliyor mu, bildirim metnine yansıyor mu.
/// <para>
/// Kendi <see cref="ApiFactory"/> örneğiyle çalışır — her örnek kendi veritabanını
/// açar. Toplamlar mutlak değerlerle doğrulandığı için başka bir test sınıfının açtığı
/// görevler bu sayıları kirletmemeli.
/// </para>
/// </summary>
public sealed class TokenUsageTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public TokenUsageTests(ApiFactory factory) => _client = factory.CreateAuthenticatedClient();

    private async Task<Guid> CreateTaskAsync(string title) =>
        (await (await _client.PostJsonAsync("/api/tasks", new { title, project = "Usage" }))
            .ReadAsync<TaskRunDetailResponse>()).Id;

    [Fact]
    public async Task Bildirilen_token_kaydedilir_ve_gun_hafta_toplamlarina_girer()
    {
        var first = await CreateTaskAsync("Token 1");
        await _client.PostJsonAsync($"/api/tasks/{first}/complete", new
        {
            success = true,
            inputTokens = 100,
            outputTokens = 200,
            cacheCreationTokens = 300,
            cacheReadTokens = 400,
        });

        var second = await CreateTaskAsync("Token 2");
        await _client.PostJsonAsync($"/api/tasks/{second}/complete", new
        {
            success = true,
            inputTokens = 1,
            outputTokens = 2,
            cacheReadTokens = 7,
        });

        // Token bildirmeyen görev ne toplamı ne de görev sayısını etkilemeli.
        var silent = await CreateTaskAsync("Token yok");
        await _client.PostJsonAsync($"/api/tasks/{silent}/complete", new { success = true });

        var detail = await (await _client.GetAsync($"/api/tasks/{first}"))
            .ReadAsync<TaskRunDetailResponse>();

        detail.CacheCreationTokens.ShouldBe(300);
        detail.CacheReadTokens.ShouldBe(400);
        detail.TotalTokens.ShouldBe(1000);

        var stats = await (await _client.GetAsync("/api/dashboard/stats?recent=10"))
            .ReadAsync<DashboardStatsResponse>();

        stats.TokenUsage.Today.TaskCount.ShouldBe(2);
        stats.TokenUsage.Today.InputTokens.ShouldBe(101);
        stats.TokenUsage.Today.OutputTokens.ShouldBe(202);
        stats.TokenUsage.Today.CacheCreationTokens.ShouldBe(300);
        stats.TokenUsage.Today.CacheReadTokens.ShouldBe(407);
        stats.TokenUsage.Today.TotalTokens.ShouldBe(1010);

        // Bugün başlayan görevler son 7 günün penceresinde de yer alır.
        stats.TokenUsage.LastSevenDays.TotalTokens.ShouldBe(1010);
    }

    [Fact]
    public async Task Bildirim_metni_gorev_ve_toplam_token_satirlarini_tasir()
    {
        var task = await CreateTaskAsync("Bildirimli");
        await _client.PostJsonAsync($"/api/tasks/{task}/complete", new
        {
            success = true,
            inputTokens = 2,
            outputTokens = 378,
            cacheCreationTokens = 599,
            cacheReadTokens = 183_501,
        });

        // Dağıtıcı testlerde kapalı: kayıt outbox'ta Pending bekler, gövdesi oradan okunur.
        var queued = (await (await _client.GetAsync($"/api/notifications?taskRunId={task}"))
            .ReadAsync<PagedResult<NotificationResponse>>()).Items.ShouldHaveSingleItem();

        queued.Body.ShouldContain("Token: 184.5k");
        queued.Body.ShouldContain("Bugün:");
        queued.Body.ShouldContain("7 gün:");
    }
}
