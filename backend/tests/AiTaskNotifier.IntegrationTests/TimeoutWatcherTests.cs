using AiTaskNotifier.Application.Contracts.Common;
using AiTaskNotifier.Application.Contracts.Notifications;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Infrastructure.Monitoring;
using AiTaskNotifier.Infrastructure.Persistence;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Zaman aşımı gözcüsü. Gözcü testlerde otomatik çalışmaz; her test kendi turunu
/// açıkça tetikler, böylece testler zamanlamaya bağımlı olmaz.
/// </summary>
public sealed class TimeoutWatcherTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public TimeoutWatcherTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    private TaskTimeoutWatcherService Watcher => _factory.Services
        .GetServices<IHostedService>()
        .OfType<TaskTimeoutWatcherService>()
        .Single();

    private async Task<TaskRunDetailResponse> CreateTaskAsync(object payload) =>
        await (await _client.PostJsonAsync("/api/tasks", payload)).ReadAsync<TaskRunDetailResponse>();

    /// <summary>Görevin son yaşam sinyalini geçmişe çeker; beklemeden zaman aşımı üretir.</summary>
    private async Task SilenceAsync(Guid taskId, TimeSpan silence)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var task = await context.TaskRuns.SingleAsync(item => item.Id == taskId);
        task.LastHeartbeatAt = DateTimeOffset.UtcNow - silence;

        await context.SaveChangesAsync();
    }

    private async Task<TaskRunDetailResponse> GetTaskAsync(Guid id) =>
        await (await _client.GetAsync($"/api/tasks/{id}")).ReadAsync<TaskRunDetailResponse>();

    [Fact]
    public async Task Sessiz_kalan_gorev_zaman_asimina_ugrar()
    {
        var task = await CreateTaskAsync(new { title = "Asılı kalan build", project = "Cosmalyze" });
        await SilenceAsync(task.Id, TimeSpan.FromMinutes(ApiFactory.DefaultTimeoutMinutes + 5));

        (await Watcher.SweepAsync()).ShouldBe(1);

        var timedOut = await GetTaskAsync(task.Id);
        timedOut.Status.ShouldBe(TaskRunStatus.TimedOut);
        timedOut.IsTerminal.ShouldBeTrue();
        timedOut.CompletedAt.ShouldNotBeNull();
        timedOut.ErrorMessage.ShouldNotBeNull().ShouldContain("sinyal göndermedi");
        timedOut.StatusHistory[^1].ToStatus.ShouldBe(TaskRunStatus.TimedOut);
    }

    [Fact]
    public async Task Zaman_asimi_bildirim_uretir()
    {
        var task = await CreateTaskAsync(new { title = "Asılı kalan test", project = "Cosmalyze" });
        await SilenceAsync(task.Id, TimeSpan.FromMinutes(ApiFactory.DefaultTimeoutMinutes + 5));

        await Watcher.SweepAsync();

        var notifications = (await (await _client.GetAsync($"/api/notifications?taskRunId={task.Id}"))
            .ReadAsync<PagedResult<NotificationResponse>>()).Items;

        var notification = notifications.ShouldHaveSingleItem();
        notification.Title.ShouldStartWith("🟠");
        notification.Priority.ShouldBe(NotificationPriority.High);
        notification.Body.ShouldContain("zaman aşımına uğradı");
    }

    [Fact]
    public async Task Sinyal_veren_gorev_dokunulmadan_kalir()
    {
        var task = await CreateTaskAsync(new { title = "Sağlıklı görev" });

        (await Watcher.SweepAsync()).ShouldBe(0);

        (await GetTaskAsync(task.Id)).Status.ShouldBe(TaskRunStatus.Running);
    }

    [Fact]
    public async Task Gorev_kendi_toleransini_belirleyebilir()
    {
        var task = await CreateTaskAsync(new { title = "Uzun süren migration", timeoutMinutes = 600 });
        await SilenceAsync(task.Id, TimeSpan.FromMinutes(ApiFactory.DefaultTimeoutMinutes + 5));

        (await Watcher.SweepAsync()).ShouldBe(0);

        (await GetTaskAsync(task.Id)).Status.ShouldBe(TaskRunStatus.Running);
    }

    [Fact]
    public async Task Sifir_tolerans_zaman_asimini_kapatir()
    {
        var task = await CreateTaskAsync(new { title = "Sonsuz izleme", timeoutMinutes = 0 });
        await SilenceAsync(task.Id, TimeSpan.FromDays(3));

        (await Watcher.SweepAsync()).ShouldBe(0);

        (await GetTaskAsync(task.Id)).Status.ShouldBe(TaskRunStatus.Running);
    }

    [Fact]
    public async Task Tamamlanmis_gorev_zaman_asimina_ugramaz()
    {
        var task = await CreateTaskAsync(new { title = "Biten görev" });
        await _client.PostJsonAsync($"/api/tasks/{task.Id}/complete", new { success = true });
        await SilenceAsync(task.Id, TimeSpan.FromDays(3));

        (await Watcher.SweepAsync()).ShouldBe(0);

        (await GetTaskAsync(task.Id)).Status.ShouldBe(TaskRunStatus.Succeeded);
    }

    [Fact]
    public async Task Gecersiz_tolerans_422_doner()
    {
        var response = await _client.PostJsonAsync("/api/tasks", new { title = "x", timeoutMinutes = 99999 });

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.UnprocessableEntity);
    }
}
