using System.Net;
using System.Text.Json;
using AiTaskNotifier.Application.Contracts.Tasks;
using AiTaskNotifier.IntegrationTests.Infrastructure;
using Shouldly;

namespace AiTaskNotifier.IntegrationTests;

/// <summary>
/// Canlı akış uç noktası (SSE). Testler bağlantıyı gerçekten açıp çerçeveleri okuyor;
/// biçimi yalnızca sunucu tarafından doğrulamak, istemcinin ayrıştıramadığı bir akışı
/// "çalışıyor" saymak olurdu.
/// </summary>
public sealed class TaskStreamTests : IClassFixture<ApiFactory>
{
    /// <summary>Olayın gelmesi için beklenecek en uzun süre.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public TaskStreamTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateAuthenticatedClient();
    }

    [Fact]
    public async Task Akis_event_stream_olarak_acilir()
    {
        using var cancellation = new CancellationTokenSource(Timeout);

        using var response = await _client.GetAsync(
            "/api/tasks/stream",
            HttpCompletionOption.ResponseHeadersRead,
            cancellation.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/event-stream");
    }

    [Fact]
    public async Task Akis_kimlik_dogrulamasi_ister()
    {
        using var anonymous = _factory.CreateClient();
        using var cancellation = new CancellationTokenSource(Timeout);

        var response = await anonymous.GetAsync(
            "/api/tasks/stream",
            HttpCompletionOption.ResponseHeadersRead,
            cancellation.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Gorev_acilinca_created_olayi_duser()
    {
        using var cancellation = new CancellationTokenSource(Timeout);

        using var response = await _client.GetAsync(
            "/api/tasks/stream",
            HttpCompletionOption.ResponseHeadersRead,
            cancellation.Token);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellation.Token);
        using var reader = new StreamReader(stream);

        // Dinleyicinin kaydı bağlantı açıldıktan sonra tamamlanıyor; olay ondan önce
        // yayınlanırsa kimseye ulaşmaz. Kısa bir bekleme yarışı kapatıyor.
        await Task.Delay(250, cancellation.Token);

        var created = await (await _client.PostJsonAsync("/api/tasks", new { title = "Akış görevi" }))
            .ReadAsync<TaskRunDetailResponse>();

        var payload = await ReadEventAsync(reader, cancellation.Token);

        payload.GetProperty("type").GetString().ShouldBe("created");
        payload.GetProperty("taskRunId").GetGuid().ShouldBe(created.Id);
        payload.GetProperty("task").GetProperty("title").GetString().ShouldBe("Akış görevi");
    }

    [Fact]
    public async Task Gorev_bitince_updated_olayi_duser()
    {
        using var cancellation = new CancellationTokenSource(Timeout);

        var task = await (await _client.PostJsonAsync("/api/tasks", new { title = "Bitecek görev" }))
            .ReadAsync<TaskRunDetailResponse>();

        using var response = await _client.GetAsync(
            "/api/tasks/stream",
            HttpCompletionOption.ResponseHeadersRead,
            cancellation.Token);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellation.Token);
        using var reader = new StreamReader(stream);

        await Task.Delay(250, cancellation.Token);

        (await _client.PostJsonAsync($"/api/tasks/{task.Id}/complete", new { success = true, notify = false }))
            .EnsureSuccessStatusCode();

        var payload = await ReadEventAsync(reader, cancellation.Token);

        payload.GetProperty("type").GetString().ShouldBe("updated");
        payload.GetProperty("taskRunId").GetGuid().ShouldBe(task.Id);
        payload.GetProperty("task").GetProperty("status").GetString().ShouldBe("Succeeded");
    }

    /// <summary>
    /// Akıştan ilk veri çerçevesini okur. Kalp atışı satırları (": ping") atlanır —
    /// bağlantının canlı olduğunu söylerler, veri taşımazlar.
    /// </summary>
    private static async Task<JsonElement> ReadEventAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal))
            {
                continue;
            }

            return JsonDocument.Parse(line[5..].Trim()).RootElement.Clone();
        }

        throw new InvalidOperationException("Akış veri çerçevesi göndermeden kapandı.");
    }
}
