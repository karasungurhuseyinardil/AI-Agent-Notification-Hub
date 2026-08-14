using System.Net;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Prometheus <c>/metrics</c> uç noktası.
/// </summary>
public sealed class MetricsTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public MetricsTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    [Fact]
    public async Task Metrikler_prometheus_metin_biciminde_doner()
    {
        var response = await _client.GetAsync("/metrics");
        response.EnsureSuccessStatusCode();

        // Kazıyıcı içerik türündeki sürüm etiketine bakar; eksikse yanıtı ayrıştırmaz.
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/plain");
        response.Content.Headers.ContentType?.Parameters
            .ShouldContain(parameter => parameter.Name == "version" && parameter.Value == "0.0.4");

        var body = await response.Content.ReadAsStringAsync();

        body.ShouldContain("# TYPE atn_tasks_total gauge");
        body.ShouldContain("atn_tasks_total{status=\"succeeded\"}");
        body.ShouldContain("# TYPE atn_task_success_rate gauge");
        body.ShouldContain("atn_notifications{state=\"pending\"}");
        body.ShouldContain("atn_build_info{version=");

        // Ondalık ayırıcı her zaman nokta olmalı: Türkçe yerelde virgül yazılsaydı
        // Prometheus satırı çöp sayıp kazımayı düşürürdü.
        body.ShouldNotContain(",0 ");
    }

    [Fact]
    public async Task Metrikler_gorev_sayacini_gunceller()
    {
        var before = await ReadGaugeAsync("atn_tasks_recorded_total");

        (await _client.PostJsonAsync("/api/tasks", new { title = $"Metrik görevi {Guid.NewGuid():N}" }))
            .EnsureSuccessStatusCode();

        (await ReadGaugeAsync("atn_tasks_recorded_total")).ShouldBe(before + 1);
    }

    [Fact]
    public async Task Metrikler_kimlik_dogrulamasi_ister()
    {
        using var anonymous = _factory.CreateClient();

        (await anonymous.GetAsync("/metrics")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<double> ReadGaugeAsync(string name)
    {
        var body = await (await _client.GetAsync("/metrics")).Content.ReadAsStringAsync();

        var line = body
            .Split('\n')
            .First(item => item.StartsWith($"{name} ", StringComparison.Ordinal));

        return double.Parse(
            line[(name.Length + 1)..].Trim(),
            System.Globalization.CultureInfo.InvariantCulture);
    }
}
