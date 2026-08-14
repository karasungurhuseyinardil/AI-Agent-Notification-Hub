using System.Globalization;
using System.Reflection;
using System.Text;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Features.Dashboard;

namespace AiTaskNotifier.Api.Endpoints;

/// <summary>
/// Prometheus'un kazıyacağı <c>/metrics</c> uç noktası.
/// </summary>
/// <remarks>
/// Sayaçlar panelin okuduğu istatistiklerin aynısıdır; ikinci bir hesap yolu açılmıyor ki
/// grafik ile panel birbirini yalanlamasın.
/// <para>
/// Uç nokta anonim değildir: sayılar kimin ne kadar iş yaptığını ve hangi kurulumun hata
/// aldığını gösterir. Prometheus kazıyıcısı isteği <c>X-Api-Key</c> ile atar
/// (<c>TaskRead</c> yetkisi yeter). Çok kullanıcılı kurulumda dönen değerler anahtarın
/// sahibine aittir — kayıt yalıtımı burada da geçerlidir.
/// </para>
/// </remarks>
public static class MetricsEndpoints
{
    /// <summary>Prometheus içerik türü; sürüm etiketi kazıyıcı tarafından beklenir.</summary>
    private const string ContentType = "text/plain; version=0.0.4; charset=utf-8";

    /// <summary>Metrik uç noktasını yönlendirme tablosuna ekler.</summary>
    /// <param name="app">Yönlendirme kurucusu.</param>
    public static IEndpointRouteBuilder MapMetricsEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet("/metrics", GetMetricsAsync)
            .WithTags("Metrics")
            .WithName("GetPrometheusMetrics")
            .WithSummary("Prometheus metin biçiminde sayaçlar")
            .RequireAuthorization(AuthorizationPolicies.TaskRead)
            .RequireRateLimiting(RateLimitPolicies.PerApiKey)
            .Produces<string>(StatusCodes.Status200OK, ContentType);

        return app;
    }

    private static async Task<IResult> GetMetricsAsync(
        IDashboardService dashboard,
        CancellationToken cancellationToken)
    {
        // recent: 1 — son görev listesi metriklerde kullanılmıyor, sıfır geçilirse servis
        // varsayılan 100 kaydı okur ve kazıma başına gereksiz sorgu maliyeti doğardı.
        var stats = await dashboard.GetStatsAsync(1, cancellationToken).ConfigureAwait(false);

        return Results.Text(Render(stats), ContentType);
    }

    private static string Render(DashboardStatsResponse stats)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0";
        var builder = new StringBuilder();

        Metric(
            builder,
            "atn_build_info",
            "gauge",
            "Uygulama sürümü; değer her zaman 1, bilgi etikette taşınır.",
            [($"{{version=\"{Escape(version)}\"}}", 1)]);

        Metric(builder, "atn_tasks_total", "gauge", "Duruma göre görev sayısı.",
        [
            ("{status=\"active\"}", stats.ActiveCount),
            ("{status=\"pending\"}", stats.PendingCount),
            ("{status=\"waiting\"}", stats.WaitingCount),
            ("{status=\"succeeded\"}", stats.SucceededCount),
            ("{status=\"failed\"}", stats.FailedCount),
            ("{status=\"cancelled\"}", stats.CancelledCount),
        ]);

        Metric(builder, "atn_tasks_recorded_total", "gauge", "Kayıtlı toplam görev sayısı.",
            [(string.Empty, stats.TotalCount)]);

        Metric(builder, "atn_tasks_today", "gauge", "Bugün başlayan görev sayısı.",
            [(string.Empty, stats.TodayCount)]);

        Metric(builder, "atn_task_success_rate", "gauge", "Biten görevlerde başarı oranı (0-1).",
            [(string.Empty, stats.SuccessRate)]);

        Metric(builder, "atn_task_duration_seconds_total", "counter", "Görevlerin toplam çalışma süresi.",
            [(string.Empty, stats.TotalDurationMs / 1000d)]);

        Metric(builder, "atn_task_duration_seconds_avg", "gauge", "Ortalama görev süresi.",
            [(string.Empty, stats.AverageDurationMs / 1000d)]);

        Metric(builder, "atn_notifications", "gauge", "Bildirim kuyruğunun durumu.",
        [
            ("{state=\"pending\"}", stats.Notifications.Pending),
            ("{state=\"failed\"}", stats.Notifications.Failed),
            ("{state=\"sent\"}", stats.Notifications.Sent),
        ]);

        Metric(builder, "atn_tokens", "gauge", "Pencere başına token tüketimi.",
        [
            ("{window=\"today\"}", stats.TokenUsage.Today.TotalTokens),
            ("{window=\"7d\"}", stats.TokenUsage.LastSevenDays.TotalTokens),
        ]);

        Metric(builder, "atn_token_cost_usd", "gauge", "Pencere başına USD maliyet; fiyatı bilinmeyen model dışarıdadır.",
        [
            ("{window=\"today\"}", (double)stats.TokenUsage.Today.CostUsd),
            ("{window=\"7d\"}", (double)stats.TokenUsage.LastSevenDays.CostUsd),
        ]);

        return builder.ToString();
    }

    /// <summary>Tek bir metriği HELP/TYPE satırlarıyla birlikte yazar.</summary>
    private static void Metric(
        StringBuilder builder,
        string name,
        string type,
        string help,
        IReadOnlyList<(string Labels, double Value)> series)
    {
        builder.Append("# HELP ").Append(name).Append(' ').Append(help).Append('\n');
        builder.Append("# TYPE ").Append(name).Append(' ').Append(type).Append('\n');

        foreach (var (labels, value) in series)
        {
            builder.Append(name).Append(labels).Append(' ').Append(Format(value)).Append('\n');
        }
    }

    /// <summary>
    /// Prometheus sayıyı nokta ayırıcıyla bekler ve üstel gösterimi kabul eder; biçim her
    /// zaman değişmez kültürle yazılır, sunucu yereli metni bozmamalı.
    /// </summary>
    private static string Format(double value) =>
        value.ToString("0.######", CultureInfo.InvariantCulture);

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("\"", "\\\"", StringComparison.Ordinal);
}
