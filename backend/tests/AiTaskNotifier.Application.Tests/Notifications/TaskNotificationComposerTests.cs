using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Features.Notifications;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using NSubstitute;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Notifications;

public sealed class TaskNotificationComposerTests
{
    private static readonly DateTimeOffset Start = new(2026, 8, 3, 10, 0, 0, TimeSpan.Zero);

    private readonly TaskNotificationComposer _composer = new();

    [Fact]
    public void Compose_kullanici_durdurdugunda_ayri_renk_ve_ilk_satir_kullanir()
    {
        var task = new TaskRun
        {
            Title = "Refactor auth",
            Project = "AcmeStore",
            ChangedFileCount = 7,
            Summary = "Kullanıcı durdurdu.",
            InterruptedByUser = true,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(4));

        var draft = _composer.Compose(task, TaskRunStatus.Running);

        // Renk yeşilden ayrışmalı: telefonda metni okumadan hangisi olduğu anlaşılsın.
        draft.Title.ShouldBe("🟣 AcmeStore · Refactor auth");

        // Yarıda kesilen iş "tamamlandı" diye bildirilmez.
        draft.Body.ShouldStartWith("Kullanıcı durdurdu");
        draft.Body.ShouldNotContain("tamamlandı");

        // O ana kadarki iş yine raporlanır.
        draft.Body.ShouldContain("7 dosya");

        // Özet en altta ikinci kez yazılmamalı.
        draft.Body.Split('\n').Count(line => line.Contains("durdurdu", StringComparison.Ordinal))
            .ShouldBe(1);
    }

    [Fact]
    public void Compose_kesinti_bayragi_yokken_normal_yesil_kalir()
    {
        var task = new TaskRun { Title = "Build", StartedAt = Start, LastHeartbeatAt = Start };
        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(1));

        var draft = _composer.Compose(task);

        draft.Title.ShouldStartWith("🟢");
        draft.Body.ShouldStartWith("Görev tamamlandı");
        draft.Body.ShouldNotContain("Kullanıcı durdurdu");
    }

    [Fact]
    public void Compose_basarili_gorev_icin_ozet_metrikleri_yazar()
    {
        var task = new TaskRun
        {
            Title = "Build",
            Project = "AcmeStore",
            Branch = "main",
            CommitSha = "abc1234567",
            MachineName = "DEV-PC",
            ChangedFileCount = 12,
            TestsPassed = 38,
            TestsTotal = 38,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(18));

        var draft = _composer.Compose(task, TaskRunStatus.TestsRunning);

        draft.Title.ShouldBe("🟢 AcmeStore · Build");

        // Ölçümler tek satırda toplanır: telefon bildiriminde her kalem ayrı satır
        // olunca alttaki kota bloğu kırpılıyordu.
        draft.Body.ShouldBe(
            "Görev tamamlandı\n" +
            "Süre: 18 dakika · 12 dosya · Test 38/38\n" +
            "main@abc1234 · DEV-PC");

        // Satır sonu platformdan bağımsız olmalı.
        draft.Body.ShouldNotContain("\r");
    }

    [Fact]
    public void Compose_panel_adresi_varsa_gorev_baglantisi_koyar()
    {
        var task = new TaskRun { Title = "Build", StartedAt = Start, LastHeartbeatAt = Start };
        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(1));

        var links = Substitute.For<IPanelLinkProvider>();
        links.TaskUrl(task.Id).Returns($"https://atn.example/tasks/{task.Id}");

        new TaskNotificationComposer(links).Compose(task).ClickUrl
            .ShouldBe($"https://atn.example/tasks/{task.Id}");
    }

    [Fact]
    public void Compose_panel_adresi_yoksa_baglanti_koymaz()
    {
        var task = new TaskRun { Title = "Build", StartedAt = Start, LastHeartbeatAt = Start };
        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(1));

        _composer.Compose(task).ClickUrl.ShouldBeNull();
    }

    [Fact]
    public void Compose_durum_icin_emoji_etiketi_uretmez()
    {
        var task = new TaskRun
        {
            Title = "Build",
            Kind = TaskKind.CodeGeneration,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(1));

        var draft = _composer.Compose(task);

        // ntfy etiket adını emojiye çevirip başlığın önüne koyuyor; başlıkta zaten renk
        // emojisi var. İkisi birden gönderilince bildirim "✅ 🟢 ..." diye geliyordu.
        draft.Tags.ShouldBe(["codegeneration"]);
    }

    [Fact]
    public void Compose_degismeyen_dosya_sayisini_yazmaz()
    {
        var task = new TaskRun
        {
            Title = "Build",
            ChangedFileCount = 0,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(1));

        _composer.Compose(task).Body.ShouldNotContain("dosya");
    }

    [Fact]
    public void Compose_uzun_istem_basligini_kirpar()
    {
        var task = new TaskRun
        {
            Title = new string('x', 200),
            Project = "AI Agent Notification Hub",
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(1));

        var title = _composer.Compose(task).Title;

        // Proje adı korunur, kırpma yalnızca görev adına uygulanır.
        title.ShouldStartWith("🟢 AI Agent Notification Hub · ");
        title.ShouldEndWith("…");
        title.Length.ShouldBeLessThanOrEqualTo(70);
    }

    [Fact]
    public void Compose_hata_durumunda_dosya_satir_ve_mesaji_one_cikarir()
    {
        var task = new TaskRun
        {
            Title = "Build",
            Project = "AcmeStore",
            ErrorFile = "CustomerService.cs",
            ErrorLine = 284,
            ErrorMessage = "NullReferenceException",
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Failed, Start.AddMinutes(3));

        var draft = _composer.Compose(task, TaskRunStatus.BuildRunning);

        draft.Title.ShouldBe("🔴 AcmeStore · Build");
        draft.Body.ShouldContain("Görev başarısız");
        draft.Body.ShouldContain("CustomerService.cs:284");
        draft.Body.ShouldContain("NullReferenceException");
    }

    [Fact]
    public void Compose_hata_onceligi_en_az_high_yapar()
    {
        var task = new TaskRun
        {
            Title = "Build",
            Priority = NotificationPriority.Low,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Failed, Start.AddMinutes(1));

        _composer.Compose(task).Priority.ShouldBe(NotificationPriority.High);
    }

    [Fact]
    public void Compose_ara_durumlarda_oncelik_dusuruyor()
    {
        var task = new TaskRun
        {
            Title = "Build",
            Priority = NotificationPriority.Urgent,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.TestsRunning, Start.AddMinutes(1));

        _composer.Compose(task).Priority.ShouldBe(NotificationPriority.Low);
    }

    [Fact]
    public void Compose_waiting_durumunda_oncelik_en_az_high_yapar()
    {
        var task = new TaskRun
        {
            Title = "Build",
            Priority = NotificationPriority.Low,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Waiting, Start.AddMinutes(1));

        _composer.Compose(task).Priority.ShouldBe(NotificationPriority.High);
    }

    [Fact]
    public void Compose_proje_yoksa_basliga_yalnizca_gorev_adini_koyar()
    {
        var task = new TaskRun
        {
            Title = "Migration",
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddSeconds(20));

        _composer.Compose(task).Title.ShouldBe("🟢 Migration");
    }

    [Fact]
    public void Compose_token_tuketimini_ve_gun_hafta_toplamlarini_yazar()
    {
        var task = CompletedTaskWithTokens();

        var usage = new TokenUsageSummary(
            Today: new TokenUsageTotals(2_000, 8_000, 40_000, 1_150_000, 3),
            LastSevenDays: new TokenUsageTotals(20_000, 90_000, 400_000, 11_600_000, 42));

        var body = _composer.Compose(task, TaskRunStatus.Running, usage).Body;

        // 2 + 378 + 599 + 183501 = 184480
        body.ShouldContain("Token: 184.5k · Bugün 1.2M · 7 gün 12.1M");
    }

    [Fact]
    public void Compose_token_ozeti_verilmezse_toplam_satirini_yazmaz()
    {
        var body = _composer.Compose(CompletedTaskWithTokens(), TaskRunStatus.Running).Body;

        body.ShouldContain("Token: 184.5k");
        body.ShouldNotContain("Bugün");
    }

    [Fact]
    public void Compose_pencereler_bossa_toplam_satirini_yazmaz()
    {
        var usage = new TokenUsageSummary(TokenUsageTotals.Empty, TokenUsageTotals.Empty);

        _composer.Compose(CompletedTaskWithTokens(), TaskRunStatus.Running, usage)
            .Body.ShouldNotContain("Bugün:");
    }

    [Fact]
    public void Compose_token_bildirilmemisse_gorev_satirini_yazmaz()
    {
        var task = new TaskRun
        {
            Title = "Build",
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(1));

        _composer.Compose(task).Body.ShouldNotContain("Token:");
    }

    private static TaskRun CompletedTaskWithTokens()
    {
        var task = new TaskRun
        {
            Title = "Refactor",
            StartedAt = Start,
            LastHeartbeatAt = Start,
            InputTokens = 2,
            OutputTokens = 378,
            CacheCreationTokens = 599,
            CacheReadTokens = 183_501,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(5));
        return task;
    }

    [Fact]
    public void Compose_usage_limitlerini_metadata_varsa_yazar()
    {
        var task = CompletedTaskWithTokens();
        var sessionResetsAt = DateTimeOffset.UtcNow.AddMinutes(6).ToString("o");
        var weeklyResetsAt = DateTimeOffset.UtcNow.AddDays(5).AddHours(12).ToString("o");
        task.MetadataJson =
            $"{{\"sessionLimitPercent\":\"26\",\"sessionResetsAt\":\"{sessionResetsAt}\"," +
            $"\"weeklyLimitPercent\":\"77\",\"weeklyResetsAt\":\"{weeklyResetsAt}\"}}";

        var body = _composer.Compose(task, TaskRunStatus.Running).Body;

        // Kota bloğu Türkçe ve başlıksız: ayrı "Usage" satırı bildirimde yer harcıyordu.
        body.ShouldNotContain("Usage");
        body.ShouldContain("Kota 5 saat: %26 · sıfırlanma 6dk");
        body.ShouldContain("Kota 7 gün: %77 · sıfırlanma 5g 11sa");
    }

    [Fact]
    public void Compose_usage_limitinde_sifirlanma_bilinmiyorsa_yalnizca_yuzdeyi_yazar()
    {
        var task = CompletedTaskWithTokens();
        task.MetadataJson = "{\"sessionLimitPercent\":\"3\",\"weeklyLimitPercent\":\"0\"}";

        var body = _composer.Compose(task, TaskRunStatus.Running).Body;

        body.ShouldContain("Kota 5 saat: %3");
        body.ShouldContain("Kota 7 gün: %0");
        body.ShouldNotContain("sıfırlanma");
    }

    [Fact]
    public void Compose_gecmis_sifirlanma_anini_yazmaz()
    {
        var task = CompletedTaskWithTokens();
        var past = DateTimeOffset.UtcNow.AddMinutes(-30).ToString("o");
        task.MetadataJson = $"{{\"weeklyLimitPercent\":\"12\",\"weeklyResetsAt\":\"{past}\"}}";

        var body = _composer.Compose(task, TaskRunStatus.Running).Body;

        body.ShouldContain("Kota 7 gün: %12");
        body.ShouldNotContain("sıfırlanma");
    }
}
