using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Infrastructure.Persistence;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Dashboard istatistiklerinin doğruluğu. Sayaçlar veritabanında hesaplandığı için
/// bu test aynı zamanda sorguların SQLite'a çevrilebildiğini de doğrular.
/// </summary>
public sealed class DashboardTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public DashboardTests(ApiFactory factory) => _client = factory.CreateAuthenticatedClient();

    [Fact]
    public async Task Gonderilemeyen_bildirim_24_saat_boyunca_uyari_olarak_gorunur()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        var task = await (await client.PostJsonAsync("/api/tasks", new { title = "x" })).ReadAsync<TaskRunDetailResponse>();
        await client.PostJsonAsync($"/api/tasks/{task.Id}/complete", new { success = true });

        async Task<NotificationHealth> HealthAfterFailureAsync(TimeSpan age)
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var record = await context.Notifications.IgnoreQueryFilters().SingleAsync();
            record.Status = NotificationDeliveryStatus.Failed;
            record.LastError = "kota doldu";
            record.CreatedAt = DateTimeOffset.UtcNow - age;
            await context.SaveChangesAsync();
            return (await (await client.GetAsync("/api/dashboard/stats")).ReadAsync<DashboardStatsResponse>()).Notifications;
        }

        var recent = await HealthAfterFailureAsync(TimeSpan.FromHours(1));
        recent.RecentlyFailed.ShouldBe(1);
        recent.RecentError.ShouldBe("kota doldu");

        var old = await HealthAfterFailureAsync(TimeSpan.FromHours(25));
        old.Failed.ShouldBe(1);
        old.RecentlyFailed.ShouldBe(0);
        old.RecentError.ShouldBeNull();
    }

    private async Task<Guid> CreateTaskAsync(object payload) =>
        (await (await _client.PostJsonAsync("/api/tasks", payload)).ReadAsync<TaskRunDetailResponse>()).Id;

    [Fact]
    public async Task Sayaclar_gorev_sonuclarini_yansitir()
    {
        var succeeded = await CreateTaskAsync(new { title = "Başarılı", project = "Dash" });
        await _client.PostJsonAsync($"/api/tasks/{succeeded}/complete", new { success = true });

        var failed = await CreateTaskAsync(new { title = "Hatalı", project = "Dash" });
        await _client.PostJsonAsync(
            $"/api/tasks/{failed}/complete",
            new { success = false, errorMessage = "patladı" });

        var running = await CreateTaskAsync(new { title = "Çalışan", project = "Dash" });
        await _client.PostJsonAsync($"/api/tasks/{running}/status", new { status = "tests_running" });

        var waiting = await CreateTaskAsync(new { title = "Bekleyen", project = "Dash" });
        await _client.PostJsonAsync($"/api/tasks/{waiting}/status", new { status = "Waiting" });

        var stats = await (await _client.GetAsync("/api/dashboard/stats?recent=10"))
            .ReadAsync<DashboardStatsResponse>();

        stats.TotalCount.ShouldBe(4);
        stats.TodayCount.ShouldBe(4);
        stats.SucceededCount.ShouldBe(1);
        stats.FailedCount.ShouldBe(1);
        stats.ActiveCount.ShouldBe(1);
        stats.WaitingCount.ShouldBe(1);
        stats.SuccessRate.ShouldBe(0.5, 0.001);
        stats.TotalDurationMs.ShouldBeGreaterThanOrEqualTo(0);
        stats.LongestTask.ShouldNotBeNull();
        stats.LatestFailure.ShouldNotBeNull();
        stats.LatestFailure.ErrorMessage.ShouldBe("patladı");
        stats.RecentTasks.Count.ShouldBe(4);
        stats.Notifications.Pending.ShouldBe(2); // iki terminal görev
    }

    [Fact]
    public async Task Meta_gecerli_enum_adlarini_bildirir()
    {
        var body = await (await _client.GetAsync("/api/meta")).Content.ReadAsStringAsync();

        body.ShouldContain("TestsRunning");
        body.ShouldContain("TimedOut");
        body.ShouldContain("Ntfy");
    }
}
