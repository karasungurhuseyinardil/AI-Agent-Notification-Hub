using AiTaskNotifier.Application.Abstractions.Realtime;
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

    /// <summary>Görevin sahibi; canlı akış dinleyicisi aynı sahiple abone olmalı.</summary>
    private async Task<Guid?> GetOwnerAsync(Guid taskId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await context.TaskRuns
            .IgnoreQueryFilters()
            .Where(item => item.Id == taskId)
            .Select(item => item.OwnerUserId)
            .SingleAsync();
    }

    private async Task<TaskRunDetailResponse> GetTaskAsync(Guid id) =>
        await (await _client.GetAsync($"/api/tasks/{id}")).ReadAsync<TaskRunDetailResponse>();

    [Fact]
    public async Task Sessiz_kalan_gorev_zaman_asimina_ugrar()
    {
        var task = await CreateTaskAsync(new { title = "Asılı kalan build", project = "AcmeStore" });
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
        var task = await CreateTaskAsync(new { title = "Asılı kalan test", project = "AcmeStore" });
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
    public async Task Zaman_asimi_canli_akisa_da_dusar()
    {
        // Gözcü arka planda çalışıyor: panelin bu geçişi görmesinin tek yolu akış. Olay
        // yayınlanmazsa görev panelde yoklama turuna kadar "çalışıyor" görünmeye devam eder.
        var events = _factory.Services.GetRequiredService<ITaskEventStream>();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        // Görev önce açılıyor: dinleyici sonra kuruluyor ki açılış olayı ("created") akışa
        // karışıp testi yanlış olayla geçirmesin.
        var task = await CreateTaskAsync(new { title = "Akışa düşecek zaman aşımı" });
        var ownerUserId = await GetOwnerAsync(task.Id);

        var listening = Task.Run(
            async () =>
            {
                await foreach (var item in events.SubscribeAsync(ownerUserId, cancellation.Token))
                {
                    return item;
                }

                return null;
            },
            cancellation.Token);

        // Dinleyicinin kaydı tamamlanmadan yayınlanan olay kimseye ulaşmaz.
        await Task.Delay(250, cancellation.Token);

        await SilenceAsync(task.Id, TimeSpan.FromMinutes(ApiFactory.DefaultTimeoutMinutes + 5));
        await Watcher.SweepAsync(cancellation.Token);

        var published = (await listening.WaitAsync(TimeSpan.FromSeconds(15), cancellation.Token))
            .ShouldNotBeNull();

        published.Type.ShouldBe("updated");
        published.TaskRunId.ShouldBe(task.Id);
        published.Task.ShouldNotBeNull().Status.ShouldBe(TaskRunStatus.TimedOut);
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
    public async Task Terk_edilmis_gorev_toleransi_kapali_olsa_da_bildirimsiz_iptal_edilir()
    {
        var task = await CreateTaskAsync(new { title = "Çöken oturum", timeoutMinutes = 0 });
        await SilenceAsync(task.Id, TimeSpan.FromDays(8));

        (await Watcher.SweepAsync()).ShouldBe(1);

        var closed = await GetTaskAsync(task.Id);
        closed.Status.ShouldBe(TaskRunStatus.Cancelled);

        // Bitiş anı son sinyaldir, bugün değil.
        closed.CompletedAt.ShouldNotBeNull().ShouldBeLessThan(DateTimeOffset.UtcNow.AddDays(-7));

        (await (await _client.GetAsync($"/api/notifications?taskRunId={task.Id}"))
            .ReadAsync<PagedResult<NotificationResponse>>()).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Bekleyen_gorev_zaman_asimina_ugramaz_ama_terk_edilince_iptal_edilir()
    {
        var task = await CreateTaskAsync(new { title = "Yanıt bekliyor" });
        await _client.PostJsonAsync($"/api/tasks/{task.Id}/status", new { status = "waiting", notify = false });

        await SilenceAsync(task.Id, TimeSpan.FromDays(3));
        (await Watcher.SweepAsync()).ShouldBe(0);
        (await GetTaskAsync(task.Id)).Status.ShouldBe(TaskRunStatus.Waiting);

        await SilenceAsync(task.Id, TimeSpan.FromDays(8));
        (await Watcher.SweepAsync()).ShouldBe(1);
        (await GetTaskAsync(task.Id)).Status.ShouldBe(TaskRunStatus.Cancelled);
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
