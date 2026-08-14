using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Infrastructure.Maintenance;
using AiTaskNotifier.Infrastructure.Persistence;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Saklama süresi temizliği. Servis testlerde otomatik çalışmaz; her test kendi turunu
/// açıkça tetikler.
/// </summary>
public sealed class RetentionTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public RetentionTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    private DataRetentionService Retention => _factory.Services
        .GetServices<IHostedService>()
        .OfType<DataRetentionService>()
        .Single();

    private async Task<TaskRunDetailResponse> CreateTaskAsync(string title) =>
        await (await _client.PostJsonAsync("/api/tasks", new { title })).ReadAsync<TaskRunDetailResponse>();

    /// <summary>
    /// Görevi gerçek uç noktadan bitirir, sonra bitiş anını geçmişe çeker.
    /// <c>CompletedAt</c> yalnızca durum geçişinde damgalandığı için doğrudan atanamıyor;
    /// değişiklik izleyicisi üzerinden yazmak, eski veriyi beklemeden üretmenin tek yolu.
    /// </summary>
    private async Task CompleteInThePastAsync(Guid taskId, TimeSpan age)
    {
        (await _client.PostJsonAsync($"/api/tasks/{taskId}/complete", new { success = true, summary = "test" }))
            .EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var task = await context.TaskRuns.IgnoreQueryFilters().SingleAsync(item => item.Id == taskId);
        context.Entry(task).Property(nameof(TaskRun.CompletedAt)).CurrentValue = DateTimeOffset.UtcNow - age;

        await context.SaveChangesAsync();
    }

    private async Task<bool> ExistsAsync(Guid taskId)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await context.TaskRuns.IgnoreQueryFilters().AnyAsync(item => item.Id == taskId);
    }

    [Fact]
    public async Task Suresi_dolmus_bitmis_gorev_silinir()
    {
        var task = await CreateTaskAsync("Silinecek eski görev");
        await CompleteInThePastAsync(task.Id, TimeSpan.FromDays(120));

        var result = await Retention.SweepAsync();

        result.DeletedTasks.ShouldBeGreaterThanOrEqualTo(1);
        (await ExistsAsync(task.Id)).ShouldBeFalse();
    }

    [Fact]
    public async Task Yeni_gorev_korunur()
    {
        var task = await CreateTaskAsync("Dünkü görev");
        await CompleteInThePastAsync(task.Id, TimeSpan.FromDays(1));

        await Retention.SweepAsync();

        (await ExistsAsync(task.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task Calisan_gorev_yasina_bakilmaksizin_korunur()
    {
        var task = await CreateTaskAsync("Çok uzun süredir çalışan görev");

        // Görev bitmedi: başlangıcı bir yıl geriye çekilse bile silinmemeli, yoksa
        // sürmekte olan iş panelden sessizce kaybolurdu.
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await context.TaskRuns.SingleAsync(item => item.Id == task.Id);
            entity.StartedAt = DateTimeOffset.UtcNow.AddDays(-365);
            await context.SaveChangesAsync();
        }

        await Retention.SweepAsync();

        (await ExistsAsync(task.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task Bitiste_bildirilen_model_maliyeti_hesaplatir()
    {
        // Görev açılırken model bilinmiyor; hook onu ancak bitişte öğreniyor. Model
        // bitişte yazılmazsa maliyet fiyatlandırılamaz ve rapor eksik kalır.
        var task = await CreateTaskAsync("Modelini bitişte bildiren görev");

        var finished = await (await _client.PostJsonAsync(
                $"/api/tasks/{task.Id}/complete",
                new
                {
                    success = true,
                    aiModel = "claude-opus-5",
                    inputTokens = 1_000_000,
                    outputTokens = 0,
                }))
            .ReadAsync<TaskRunDetailResponse>();

        finished.AiModel.ShouldBe("claude-opus-5");
        finished.CostUsd.ShouldBe(5m); // 1M girdi × 5 USD/1M
    }

    [Fact]
    public async Task Gorev_silindiginde_gunlukleri_de_gider()
    {
        var task = await CreateTaskAsync("Günlüklü görev");

        (await _client.PostJsonAsync(
                $"/api/tasks/{task.Id}/logs",
                new { level = "Information", message = "adım 1" }))
            .EnsureSuccessStatusCode();

        await CompleteInThePastAsync(task.Id, TimeSpan.FromDays(120));
        await Retention.SweepAsync();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        (await context.Set<TaskLog>().IgnoreQueryFilters().AnyAsync(log => log.TaskRunId == task.Id))
            .ShouldBeFalse();
    }
}
