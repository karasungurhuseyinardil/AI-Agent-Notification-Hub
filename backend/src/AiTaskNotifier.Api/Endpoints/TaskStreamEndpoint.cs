using System.Text.Json;
using AiTaskNotifier.Application.Abstractions.Realtime;
using AiTaskNotifier.Application.Abstractions.Security;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Görev değişikliklerini canlı yayan <c>text/event-stream</c> uç noktası.
/// </summary>
/// <remarks>
/// Panel bunu dinlerken sayaçları saniyede bir yoklamak zorunda kalmıyor. Taşıma olarak SSE
/// seçildi: akış tek yönlü ve tarayıcı isteğe normal başlıklarını (API anahtarı, oturum
/// çerezi) koyabiliyor. WebSocket el sıkışmasına tarayıcı özel başlık koyamadığı için orada
/// anahtarın sorgu dizesinden geçmesi gerekirdi; sorgu dizeleri ise vekil ve sunucu
/// günlüklerine düşer.
/// </remarks>
public static class TaskStreamEndpoint
{
    /// <summary>Bağlantının açık olduğunu doğrulayan yorum satırının aralığı.</summary>
    /// <remarks>
    /// Ters vekiller ve barındırma platformları sessiz bağlantıyı bir süre sonra kapatır;
    /// düzenli kalp atışı hem bunu önler hem de istemcinin kopuşu fark etmesini sağlar.
    /// </remarks>
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(20);


    /// <summary>Canlı akış uç noktasını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapTaskStreamEndpoint(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet("/api/tasks/stream", StreamAsync)
            .WithTags("Tasks")
            .WithName("StreamTasks")
            .WithSummary("Görev değişikliklerini canlı yayınlar (SSE)")
            .WithDescription(
                "Yanıt text/event-stream'dir ve bağlantı kapanana kadar açık kalır. Her olay " +
                "{ type, taskRunId, task, at } taşır; type: created | updated | deleted. " +
                "20 saniyede bir yorum satırı (kalp atışı) gönderilir.")
            // Hız sınırı bilerek uygulanmıyor: bu, saatlerce açık kalan tek bir istek.
            // Sınır istek sayısını sayıyor; akışı kapsama almak, uzun süre açık duran panelin
            // kotayı kendi başına tüketmesi demek olurdu.
            .RequireAuthorization(AuthorizationPolicies.TaskRead)
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream");

        return app;
    }

    private static async Task StreamAsync(
        HttpContext context,
        ITaskEventStream events,
        ICurrentActor actor,
        IOptions<JsonOptions> jsonOptions,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var response = context.Response;

        // Uygulamanın kendi seçenekleri kullanılıyor: burada ayrı bir seçenek nesnesi
        // kurulsaydı enum'lar sayı olarak çıkardı ve akış, aynı verinin REST yanıtından
        // farklı bir şekle sahip olurdu.
        var serializerOptions = jsonOptions.Value.SerializerOptions;

        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache, no-transform";

        // Ters vekilin yanıtı tamponlaması akışı işlevsiz bırakır: olaylar bağlantı
        // kapanana kadar istemciye ulaşmaz. nginx bu başlığı tanır.
        response.Headers["X-Accel-Buffering"] = "no";

        var logger = loggerFactory.CreateLogger(typeof(TaskStreamEndpoint).FullName!);
        var ownerUserId = actor.UserId;

        // Olay döngüsü ve kalp atışı aynı gövdeye yazıyor; HttpResponse eşzamanlı yazmaya
        // uygun değil, iki akış iç içe geçerse çerçeveler bozulur. Kalp atışı kopuk sokete
        // çarptığında bağlı belirteci iptal eder ki ana abonelik askıda kalmasın.
        using var writeLock = new SemaphoreSlim(1, 1);
        using var heartbeat = new PeriodicTimer(HeartbeatInterval);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        Task? heartbeatTask = null;

        try
        {
            await response.Body.FlushAsync(linkedCts.Token).ConfigureAwait(false);

            heartbeatTask = HeartbeatLoopAsync(response, heartbeat, writeLock, linkedCts);

            await foreach (var taskEvent in events.SubscribeAsync(ownerUserId, linkedCts.Token).ConfigureAwait(false))
            {
                var payload = JsonSerializer.Serialize(taskEvent, serializerOptions);
                await WriteAsync(response, writeLock, $"data: {payload}\n\n", linkedCts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // İstemci sekmeyi kapattı; akış uç noktasının normal bitiş yolu budur.
        }
        catch (IOException)
        {
            // Bağlantı ani koptu; normal istemci ayrılışı.
        }
        catch (Exception exception)
        {
            // Yanıt gövdesi çoktan akmaya başladı: ProblemDetails yazılamaz, yalnızca
            // günlüğe düşer ve bağlantı kapanır. İstemci yeniden bağlanır.
            logger.LogWarning(exception, "Canlı akış beklenmedik şekilde kapandı.");
        }
        finally
        {
            await linkedCts.CancelAsync().ConfigureAwait(false);
            heartbeat.Dispose();

            if (heartbeatTask is not null)
            {
                await heartbeatTask.ConfigureAwait(false);
            }
        }
    }

    private static async Task HeartbeatLoopAsync(
        HttpResponse response,
        PeriodicTimer timer,
        SemaphoreSlim writeLock,
        CancellationTokenSource linkedCts)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(linkedCts.Token).ConfigureAwait(false))
            {
                await WriteAsync(response, writeLock, ": ping\n\n", linkedCts.Token).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or IOException)
        {
            // Bağlantı kapandı ya da akış sona erdi; ana döngüyü de uyandırıp çıkar.
            await linkedCts.CancelAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Gövdeye tek seferde bir yazıcı girsin diye kilitli yazar.</summary>
    private static async Task WriteAsync(
        HttpResponse response,
        SemaphoreSlim writeLock,
        string payload,
        CancellationToken cancellationToken)
    {
        await writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await response.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
            await response.Body.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            writeLock.Release();
        }
    }
}
