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
    /// <summary>
    /// Başlığın emoji hariç üst sınırı. Telefonda bildirim başlığı yaklaşık bu uzunlukta
    /// iki satıra sığar; ötesi gövdeyi ekrandan iter.
    /// </summary>
    private const int HeadingMaxLength = 64;

    private readonly IPanelLinkProvider? _links;

    /// <summary>Yeni bir <see cref="TaskNotificationComposer"/> oluşturur.</summary>
    /// <param name="links">
    /// Panel bağlantısı üretici. Verilmezse bildirim bağlantısız kalır — metin üretimi
    /// panel adresine bağımlı olmamalı, bu yüzden bağımlılık isteğe bağlıdır.
    /// </param>
    public TaskNotificationComposer(IPanelLinkProvider? links = null) => _links = links;

    /// <inheritdoc />
    public NotificationDraft Compose(
        TaskRun task,
        TaskRunStatus? previousStatus = null,
        TokenUsageSummary? tokenUsage = null)
    {
        ArgumentNullException.ThrowIfNull(task);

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
            $"{Decorate(task)} {BuildHeading(task)}",
            body.ToString().TrimEnd(),
            ResolvePriority(task),
            BuildTags(task),

            // Bildirime dokununca panelde görevin ayrıntısı açılır. Panel adresi
            // yapılandırılmamışsa bağlantı hiç konmaz.
            ClickUrl: _links?.TaskUrl(task.Id),
            Context: BuildContext(task));
    }

    /// <summary>
    /// Yorum kanallarının hedefi çözmek için ihtiyaç duyduğu alanlar. Gönderim arka planda
    /// ve çok sonra yapılabildiği için sağlayıcının o an göreve erişimi yok; bilgi kayda
    /// buradan taşınıyor.
    /// </summary>
    private static IReadOnlyDictionary<string, string>? BuildContext(TaskRun task)
    {
        var metadata = JsonDictionary.Deserialize(task.MetadataJson);
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["taskRunId"] = task.Id.ToString(),
            ["status"] = task.Status.ToString(),
        };

        Copy(metadata, context, RepositoryLinks.RemoteUrlMetadataKey);
        Copy(metadata, context, RepositoryLinks.PullRequestMetadataKey);

        if (!string.IsNullOrWhiteSpace(task.Branch))
        {
            context["branch"] = task.Branch;
        }

        if (!string.IsNullOrWhiteSpace(task.CommitSha))
        {
            context["commitSha"] = task.CommitSha;
        }

        return context;
    }

    private static void Copy(
        IReadOnlyDictionary<string, string> source,
        IDictionary<string, string> target,
        string key)
    {
        if (source.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            target[key] = value;
        }
    }

    /// <summary>
    /// Başlık: "Proje · Görev". Görev adı istemin kendisi olabildiği için uzunluk sınırı
    /// şart — telefon bildirimi başlığı dört satıra sarınca gövdedeki sayılar ekrandan
    /// taşıyor. Kırpma yalnızca görev adına uygulanır: proje adı hangi işin bittiğini
    /// söyleyen kısım, o düşmemeli.
    /// </summary>
    private static string BuildHeading(TaskRun task)
    {
        if (string.IsNullOrWhiteSpace(task.Project))
        {
            return Truncate(task.Title, HeadingMaxLength);
        }

        var project = Truncate(task.Project, 32);
        var remaining = Math.Max(24, HeadingMaxLength - project.Length - 3);

        return $"{project} · {Truncate(task.Title, remaining)}";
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

    /// <summary>
    /// Ölçümler iki satırda toplanır: ne kadar sürdü/ne değişti, sonra nerede çalıştı.
    /// Her kalem ayrı satıra yazılınca bildirim telefonda sekiz satıra çıkıyor ve altta
    /// kalan kota bloğu kırpılıyordu.
    /// </summary>
    private static void AppendMetrics(StringBuilder body, TaskRun task)
    {
        var work = new List<string>(3);

        if (task.DurationMs is { } duration)
        {
            work.Add($"Süre: {DurationFormatter.Humanize(duration)}");
        }

        // Sıfır dosya bilgi taşımaz: değişiklik yoksa satırı hiç yazma.
        if (task.ChangedFileCount is > 0 and var files)
        {
            work.Add($"{files} dosya");
        }

        if (task.TestsTotal is { } total)
        {
            work.Add($"Test {task.TestsPassed ?? 0}/{total}");
        }

        Join(body, work);

        var origin = new List<string>(2);

        if (!string.IsNullOrWhiteSpace(task.Branch) || !string.IsNullOrWhiteSpace(task.CommitSha))
        {
            origin.Add(FormatRevision(task));
        }

        if (!string.IsNullOrWhiteSpace(task.MachineName))
        {
            origin.Add(task.MachineName);
        }

        Join(body, origin);
    }

    /// <summary>Dal ve commit tek parça: <c>main@75ae65f</c>. Biri eksikse var olan yazılır.</summary>
    private static string FormatRevision(TaskRun task)
    {
        var commit = task.CommitSha is { Length: > 0 } sha
            ? (sha.Length > 7 ? sha[..7] : sha)
            : null;

        if (string.IsNullOrWhiteSpace(task.Branch))
        {
            return commit!;
        }

        return commit is null ? task.Branch : $"{task.Branch}@{commit}";
    }

    /// <summary>
    /// Bu görevin tüketimi ve — verildiyse — gün/hafta toplamları. Toplamlar depodan
    /// gelir; composer hesap yapmaz, yalnızca biçimlendirir.
    /// </summary>
    private static void AppendTokenUsage(StringBuilder body, TaskRun task, TokenUsageSummary? usage)
    {
        var parts = new List<string>(3);

        if (task.TotalTokens is > 0 and var tokens)
        {
            parts.Add($"Token: {FormatTokens(tokens)}");
        }

        if (usage is not null && (usage.Today.TotalTokens > 0 || usage.LastSevenDays.TotalTokens > 0))
        {
            parts.Add($"Bugün {FormatTokens(usage.Today.TotalTokens)}");
            parts.Add($"7 gün {FormatTokens(usage.LastSevenDays.TotalTokens)}");
        }

        Join(body, parts);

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

        // "Usage" başlık satırı kaldırıldı: iki satırın kendisi zaten "Kota" diye başlıyor,
        // ayrı başlık bildirimde bir satırı boşa harcıyordu.
        if (!string.IsNullOrEmpty(sessionPercentStr))
        {
            Line(body, UsageLine("Kota 5 saat", sessionPercentStr, sessionResetsAtStr));
        }

        if (!string.IsNullOrEmpty(weeklyPercentStr))
        {
            Line(body, UsageLine("Kota 7 gün", weeklyPercentStr, weeklyResetsAtStr));
        }
    }

    /// <summary>
    /// Pencere adı, yüzde ve — sıfırlanma anı biliniyorsa — kalan süre tek satırda.
    /// Telefon bildiriminde her kalem ayrı satıra bölünürse kota bloğu ekranı kaplıyor.
    /// </summary>
    private static string UsageLine(string window, string percent, string? resetsAtStr)
    {
        var line = $"{window}: %{percent}";

        if (string.IsNullOrEmpty(resetsAtStr) || !DateTimeOffset.TryParse(
                resetsAtStr,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var resetsAt))
        {
            return line;
        }

        var remaining = resetsAt - DateTimeOffset.UtcNow;
        return remaining > TimeSpan.Zero ? $"{line} · sıfırlanma {FormatTimeSpan(remaining)}" : line;
    }

    /// <summary>
    /// Kalan süreyi en anlamlı iki birimle yazar. Haftalık pencere günlerce sürebildiği
    /// için gün birimi şart: 5 gün "120sa" olarak okunmamalı.
    /// </summary>
    private static string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalDays >= 1)
        {
            var days = (int)ts.TotalDays;
            var hours = ts.Hours;
            return hours > 0 ? $"{days}g {hours}sa" : $"{days}g";
        }

        if (ts.TotalHours >= 1)
        {
            var hours = (int)ts.TotalHours;
            var mins = ts.Minutes;
            return mins > 0 ? $"{hours}sa {mins}dk" : $"{hours}sa";
        }

        var minutes = Math.Max(1, (int)Math.Round(ts.TotalMinutes));
        return $"{minutes}dk";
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
    /// Bildirimin rengi. Kullanıcı durdurduğunda mor kullanılıyor: yeşil "işini bitirdi",
    /// kırmızı "patladı", mor ise "yarıda kesildi" demek. Telefonda metni okumadan hangisi
    /// olduğu ayırt edilebilsin diye ayrı bir renk şart.
    /// </summary>
    private static string Decorate(TaskRun task) =>
        task.InterruptedByUser && TaskStatusRules.IsTerminal(task.Status)
            ? "🟣"
            : DecorateStatus(task.Status);

    private static string DecorateStatus(TaskRunStatus status) => status switch
    {
        TaskRunStatus.Pending => "⚪",
        TaskRunStatus.Running => "🔵",
        TaskRunStatus.Waiting => "🟡",
        TaskRunStatus.BuildRunning => "🔨",
        TaskRunStatus.TestsRunning => "🧪",
        TaskRunStatus.Succeeded => "🟢",
        TaskRunStatus.Failed => "🔴",
        TaskRunStatus.Cancelled => "⚫",
        TaskRunStatus.TimedOut => "🟠",
        _ => "⚪",
    };

    /// <summary>
    /// Durum için ayrıca emoji etiketi üretilmez. ntfy etiket adlarını emojiye çevirip
    /// başlığın önüne koyuyor; başlıkta zaten renk emojisi olduğu için bildirim
    /// "✅ 🟢 Proje · Görev" diye çift emojiyle geliyordu. Renk başlıkta kalır — orası
    /// kanaldan bağımsız; etiket listesi yalnızca görev türünü taşır.
    /// </summary>
    private static IReadOnlyList<string> BuildTags(TaskRun task) =>
        task.Kind == TaskKind.Other ? [] : [task.Kind.ToString().ToLowerInvariant()];

    /// <summary>Parçaları " · " ile tek satırda birleştirir; hiç parça yoksa satır yazılmaz.</summary>
    private static void Join(StringBuilder body, List<string> parts)
    {
        if (parts.Count > 0)
        {
            Line(body, string.Join(" · ", parts));
        }
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : string.Concat(value.AsSpan(0, max - 1).TrimEnd(), "…");

    /// <summary>
    /// Satır sonu olarak her zaman <c>\n</c> kullanır. <c>AppendLine</c> platform bağımlı
    /// çalışır ve Windows'ta gövdeye CRLF koyar; bildirim metni sunucu işletim sistemine
    /// göre değişmemelidir.
    /// </summary>
    private static void Line(StringBuilder body, string text) => body.Append(text).Append('\n');
}
