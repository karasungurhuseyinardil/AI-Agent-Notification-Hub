using System.Globalization;
using System.Text;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Domain.Rules;

namespace AiTaskNotifier.Application.Features.Notifications;

/// <summary>
/// Görev durumundan telefonda tek bakışta okunabilir bildirim metni üretir.
/// Saf fonksiyondur: dış bağımlılığı yoktur, birim testi doğrudan yazılabilir.
/// </summary>
public sealed class TaskNotificationComposer : ITaskNotificationComposer
{
    /// <inheritdoc />
    public NotificationDraft Compose(
        TaskRun task,
        TaskRunStatus? previousStatus = null,
        TokenUsageSummary? tokenUsage = null)
    {
        ArgumentNullException.ThrowIfNull(task);

        var (emoji, tag) = Decorate(task);
        var heading = string.IsNullOrWhiteSpace(task.Project)
            ? task.Title
            : $"{task.Project} · {task.Title}";

        var body = new StringBuilder();
        Line(body, Headline(task, previousStatus));

        if (TaskStatusRules.IsFailure(task.Status))
        {
            AppendFailureDetails(body, task);
        }

        AppendMetrics(body, task);
        AppendTokenUsage(body, task, tokenUsage);

        // Özet en sona: sayıların altında serbest metin olarak okunur. Kesintide özet
        // atlanır — bilgi zaten ilk satırda, iki kez yazmak bildirimi uzatırdı.
        if (!string.IsNullOrWhiteSpace(task.Summary)
            && !TaskStatusRules.IsFailure(task.Status)
            && !task.InterruptedByUser)
        {
            Line(body, Truncate(task.Summary, 300));
        }

        return new NotificationDraft(
            $"{emoji} {heading}",
            body.ToString().TrimEnd(),
            ResolvePriority(task),
            BuildTags(task, tag),
            ClickUrl: null);
    }

    /// <summary>
    /// İlk satır. Kullanıcı durdurduysa neden bittiği durum metninin yanına eklenir:
    /// alt satıra koymak, telefonda kısa gösterilen bildirimlerde kırpılıp kaybolmasına
    /// yol açıyordu.
    /// </summary>
    private static string Headline(TaskRun task, TaskRunStatus? previousStatus)
    {
        var headline = StatusHeadline(task, previousStatus);

        return task.InterruptedByUser && TaskStatusRules.IsTerminal(task.Status)
            ? $"{headline} · Kullanıcı durdurdu"
            : headline;
    }

    private static string StatusHeadline(TaskRun task, TaskRunStatus? previousStatus) => task.Status switch
    {
        TaskRunStatus.Pending => "Görev kuyruğa alındı",
        TaskRunStatus.Running => previousStatus is null ? "Görev başladı" : "Görev çalışıyor",
        TaskRunStatus.Waiting => "Görev bekliyor",
        TaskRunStatus.BuildRunning => "Build çalışıyor",
        TaskRunStatus.TestsRunning => "Testler çalışıyor",
        TaskRunStatus.Succeeded => "Görev tamamlandı",
        TaskRunStatus.Failed => "Görev başarısız",
        TaskRunStatus.Cancelled => "Görev iptal edildi",
        TaskRunStatus.TimedOut => "Görev zaman aşımına uğradı",
        _ => task.Status.ToString(),
    };

    private static void AppendFailureDetails(StringBuilder body, TaskRun task)
    {
        if (!string.IsNullOrWhiteSpace(task.ErrorFile))
        {
            Line(body, task.ErrorLine is > 0
                ? $"{task.ErrorFile}:{task.ErrorLine}"
                : task.ErrorFile);
        }

        if (!string.IsNullOrWhiteSpace(task.ErrorMessage))
        {
            Line(body, Truncate(task.ErrorMessage, 300));
        }
    }

    private static void AppendMetrics(StringBuilder body, TaskRun task)
    {
        if (task.DurationMs is { } duration)
        {
            Line(body, $"Süre: {DurationFormatter.Humanize(duration)}");
        }

        if (task.ChangedFileCount is { } files)
        {
            Line(body, $"Dosya: {files}");
        }

        if (task.TestsTotal is { } total)
        {
            Line(body, $"Test: {task.TestsPassed ?? 0}/{total}");
        }

        if (!string.IsNullOrWhiteSpace(task.Branch))
        {
            Line(body, $"Branch: {task.Branch}");
        }

        if (!string.IsNullOrWhiteSpace(task.CommitSha))
        {
            var commit = task.CommitSha.Length > 7 ? task.CommitSha[..7] : task.CommitSha;
            Line(body, $"Commit: {commit}");
        }

        if (!string.IsNullOrWhiteSpace(task.MachineName))
        {
            Line(body, $"Makine: {task.MachineName}");
        }
    }

    /// <summary>
    /// Bu görevin tüketimi ve — verildiyse — gün/hafta toplamları. Toplamlar depodan
    /// gelir; composer hesap yapmaz, yalnızca biçimlendirir.
    /// </summary>
    private static void AppendTokenUsage(StringBuilder body, TaskRun task, TokenUsageSummary? usage)
    {
        if (task.TotalTokens is > 0 and var tokens)
        {
            Line(body, $"Token: {FormatTokens(tokens)}");
        }

        if (usage is not null && (usage.Today.TotalTokens > 0 || usage.LastSevenDays.TotalTokens > 0))
        {
            Line(
                body,
                $"Bugün: {FormatTokens(usage.Today.TotalTokens)} · " +
                $"7 gün: {FormatTokens(usage.LastSevenDays.TotalTokens)}");
        }

        AppendUsageLimits(body, task);
    }

    private static void AppendUsageLimits(StringBuilder body, TaskRun task)
    {
        if (string.IsNullOrWhiteSpace(task.MetadataJson))
        {
            return;
        }

        var metadata = JsonDictionary.Deserialize(task.MetadataJson);
        if (metadata.Count == 0)
        {
            return;
        }

        metadata.TryGetValue("sessionLimitPercent", out var sessionPercentStr);
        metadata.TryGetValue("sessionResetsAt", out var sessionResetsAtStr);
        metadata.TryGetValue("weeklyLimitPercent", out var weeklyPercentStr);
        metadata.TryGetValue("weeklyResetsAt", out var weeklyResetsAtStr);

        if (string.IsNullOrEmpty(sessionPercentStr) && string.IsNullOrEmpty(weeklyPercentStr))
        {
            return;
        }

        Line(body, "Usage");

        if (!string.IsNullOrEmpty(sessionPercentStr))
        {
            Line(body, UsageLine("Session (5hr)", sessionPercentStr, sessionResetsAtStr));
        }

        if (!string.IsNullOrEmpty(weeklyPercentStr))
        {
            Line(body, UsageLine("Weekly (7 day)", weeklyPercentStr, weeklyResetsAtStr));
        }
    }

    /// <summary>
    /// Pencere adı, yüzde ve — sıfırlanma anı biliniyorsa — kalan süre tek satırda.
    /// Telefon bildiriminde her kalem ayrı satıra bölünürse kota bloğu ekranı kaplıyor.
    /// </summary>
    private static string UsageLine(string window, string percent, string? resetsAtStr)
    {
        var line = $"{window} {percent}%";

        if (string.IsNullOrEmpty(resetsAtStr) || !DateTimeOffset.TryParse(
                resetsAtStr,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var resetsAt))
        {
            return line;
        }

        var remaining = resetsAt - DateTimeOffset.UtcNow;
        return remaining > TimeSpan.Zero ? $"{line} Resets in {FormatTimeSpan(remaining)}" : line;
    }

    /// <summary>
    /// Kalan süreyi en anlamlı iki birimle yazar. Haftalık pencere günlerce sürebildiği
    /// için gün birimi şart: 5 gün "120h" olarak okunmamalı.
    /// </summary>
    private static string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalDays >= 1)
        {
            var days = (int)ts.TotalDays;
            var hours = ts.Hours;
            return hours > 0 ? $"{days}d {hours}h" : $"{days}d";
        }

        if (ts.TotalHours >= 1)
        {
            var hours = (int)ts.TotalHours;
            var mins = ts.Minutes;
            return mins > 0 ? $"{hours}h {mins}m" : $"{hours}h";
        }

        var minutes = Math.Max(1, (int)Math.Round(ts.TotalMinutes));
        return $"{minutes}m";
    }

    /// <summary>
    /// Telefon bildirimi dar: 183501 yerine "183.5k" okunur. Ayırıcı her zaman nokta —
    /// uygulama <c>InvariantGlobalization</c> ile derleniyor, sunucu yereli metni
    /// değiştirmemeli.
    /// </summary>
    private static string FormatTokens(long value) => value switch
    {
        >= 1_000_000 => $"{value / 1_000_000d:0.#}M".Replace(",", ".", StringComparison.Ordinal),
        >= 1_000 => $"{value / 1_000d:0.#}k".Replace(",", ".", StringComparison.Ordinal),
        _ => value.ToString(CultureInfo.InvariantCulture),
    };

    private static NotificationPriority ResolvePriority(TaskRun task)
    {
        if (TaskStatusRules.IsFailure(task.Status))
        {
            return task.Priority < NotificationPriority.High ? NotificationPriority.High : task.Priority;
        }

        // Waiting insan müdahalesi bekliyor demek: telefon titremezse bildirimin anlamı kalmaz.
        if (task.Status == TaskRunStatus.Waiting)
        {
            return task.Priority < NotificationPriority.High ? NotificationPriority.High : task.Priority;
        }

        if (!TaskStatusRules.IsTerminal(task.Status))
        {
            return NotificationPriority.Low;
        }

        return task.Priority;
    }

    /// <summary>
    /// Bildirimin rengi ve etiketi. Kullanıcı durdurduğunda mor kullanılıyor: yeşil
    /// "işini bitirdi", kırmızı "patladı", mor ise "yarıda kesildi" demek. Telefonda
    /// metni okumadan hangisi olduğu ayırt edilebilsin diye ayrı bir renk şart.
    /// </summary>
    private static (string Emoji, string Tag) Decorate(TaskRun task)
    {
        if (task.InterruptedByUser && TaskStatusRules.IsTerminal(task.Status))
        {
            return ("🟣", "purple_circle");
        }

        return DecorateStatus(task.Status);
    }

    private static (string Emoji, string Tag) DecorateStatus(TaskRunStatus status) => status switch
    {
        TaskRunStatus.Pending => ("⚪", "hourglass"),
        TaskRunStatus.Running => ("🔵", "gear"),
        TaskRunStatus.Waiting => ("🟡", "hourglass_flowing_sand"),
        TaskRunStatus.BuildRunning => ("🔨", "hammer"),
        TaskRunStatus.TestsRunning => ("🧪", "test_tube"),
        TaskRunStatus.Succeeded => ("🟢", "white_check_mark"),
        TaskRunStatus.Failed => ("🔴", "rotating_light"),
        TaskRunStatus.Cancelled => ("⚫", "no_entry"),
        TaskRunStatus.TimedOut => ("🟠", "alarm_clock"),
        _ => ("⚪", "grey_question"),
    };

    private static IReadOnlyList<string> BuildTags(TaskRun task, string statusTag)
    {
        var tags = new List<string> { statusTag };

        if (task.Kind != TaskKind.Other)
        {
            tags.Add(task.Kind.ToString().ToLowerInvariant());
        }

        return tags;
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : string.Concat(value.AsSpan(0, max - 1), "…");

    /// <summary>
    /// Satır sonu olarak her zaman <c>\n</c> kullanır. <c>AppendLine</c> platform bağımlı
    /// çalışır ve Windows'ta gövdeye CRLF koyar; bildirim metni sunucu işletim sistemine
    /// göre değişmemelidir.
    /// </summary>
    private static void Line(StringBuilder body, string text) => body.Append(text).Append('\n');
}
