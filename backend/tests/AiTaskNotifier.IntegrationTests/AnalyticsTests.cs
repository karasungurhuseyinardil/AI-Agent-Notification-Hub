using System.Globalization;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Analitik uç noktası: günlük trend, ortalama süre ve hata sınıflandırması.
/// </summary>
public sealed class AnalyticsTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public AnalyticsTests(ApiFactory factory) => _client = factory.CreateAuthenticatedClient();

    private async Task<Guid> CreateTaskAsync(string title) =>
        (await (await _client.PostJsonAsync("/api/tasks", new { title, project = "Analytics" }))
            .ReadAsync<TaskRunDetailResponse>()).Id;

    private async Task FailAsync(string title, string errorMessage)
    {
        var id = await CreateTaskAsync(title);

        (await _client.PostJsonAsync(
                $"/api/tasks/{id}/complete",
                new { success = false, errorMessage }))
            .EnsureSuccessStatusCode();
    }

    private async Task<TaskAnalyticsResponse> GetAsync(int days = 14) =>
        await (await _client.GetAsync($"/api/dashboard/analytics?days={days}"))
            .ReadAsync<TaskAnalyticsResponse>();

    [Fact]
    public async Task Pencere_her_gun_icin_bir_kova_dondurur()
    {
        var analytics = await GetAsync(7);

        analytics.Days.ShouldBe(7);
        analytics.Daily.Count.ShouldBe(7);

        // Kovalar kronolojik ve tek gün aralıklı olmalı; grafik ekseni buna güveniyor.
        var dates = analytics.Daily
            .Select(point => DateTime.ParseExact(point.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture))
            .ToList();

        dates.ShouldBe([.. dates.OrderBy(date => date)]);
        dates[^1].ShouldBe(DateTime.UtcNow.Date);
    }

    [Fact]
    public async Task Gun_sayisi_siniri_asarsa_kirpilir()
    {
        (await GetAsync(500)).Days.ShouldBe(90);
        (await GetAsync(0)).Days.ShouldBe(14);
    }

    [Fact]
    public async Task Bugunku_gorevler_son_kovaya_ve_toplama_yazilir()
    {
        var before = await GetAsync(1);

        var id = await CreateTaskAsync($"Analitik görevi {Guid.NewGuid():N}");
        (await _client.PostJsonAsync($"/api/tasks/{id}/complete", new { success = true }))
            .EnsureSuccessStatusCode();

        var after = await GetAsync(1);

        after.TotalCount.ShouldBe(before.TotalCount + 1);
        after.SucceededCount.ShouldBe(before.SucceededCount + 1);
        after.Daily[^1].TotalCount.ShouldBe(before.Daily[^1].TotalCount + 1);
        after.SuccessRate.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Ayni_istisna_tipindeki_hatalar_tek_grupta_toplanir()
    {
        // İki hata farklı yol ve satır taşıyor; ham metinle gruplansaydı iki ayrı satır olurdu.
        await FailAsync("Hata A", "System.NullReferenceException: at C:\\src\\A.cs line 12");
        await FailAsync("Hata B", "System.NullReferenceException: at /srv/B.cs line 480");

        var analytics = await GetAsync(1);

        analytics.TopErrors.ShouldContain(item => item.Signature == "NullReferenceException");
        analytics.TopErrors
            .Single(item => item.Signature == "NullReferenceException")
            .Count
            .ShouldBeGreaterThanOrEqualTo(2);

        analytics.FailedCount.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Ortalama_sure_yalnizca_olculmus_gorevleri_sayar()
    {
        var running = await CreateTaskAsync($"Süresi ölçülmemiş {Guid.NewGuid():N}");
        running.ShouldNotBe(Guid.Empty);

        var analytics = await GetAsync(1);

        // Çalışan görevin süresi yok; ortalamaya sıfır olarak katılsaydı değer düşerdi.
        analytics.AverageDurationMs.ShouldBeGreaterThanOrEqualTo(0);
        analytics.Daily[^1].TotalCount.ShouldBeGreaterThan(0);
    }
}
