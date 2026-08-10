using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Features.Notifications;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Notifications;

public sealed class TaskNotificationComposerTests
{
    private static readonly DateTimeOffset Start = new(2026, 8, 3, 10, 0, 0, TimeSpan.Zero);

    private readonly TaskNotificationComposer _composer = new();

    [Fact]
    public void Compose_kullanici_durdurdugunda_ayri_renk_ve_baslik_yani_kullanir()
    {
        var task = new TaskRun
        {
            Title = "Refactor auth",
            Project = "Cosmalyze",
            ChangedFileCount = 7,
            Summary = "Kullanıcı durdurdu.",
            InterruptedByUser = true,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(4));

        var draft = _composer.Compose(task, TaskRunStatus.Running);

        // Renk yeşilden ayrışmalı: telefonda metni okumadan hangisi olduğu anlaşılsın.
        draft.Title.ShouldBe("🟣 Cosmalyze · Refactor auth");
        draft.Tags.ShouldContain("purple_circle");

        // Gerekçe ilk satırda, durum metninin yanında.
        draft.Body.ShouldStartWith("Görev tamamlandı · Kullanıcı durdurdu");

        // O ana kadarki iş yine raporlanır.
        draft.Body.ShouldContain("Dosya: 7");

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
            Project = "Cosmalyze",
            Branch = "main",
            CommitSha = "abc1234567",
            ChangedFileCount = 12,
            TestsPassed = 38,
            TestsTotal = 38,
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(18));

        var draft = _composer.Compose(task, TaskRunStatus.TestsRunning);

        draft.Title.ShouldBe("🟢 Cosmalyze · Build");
        draft.Body.ShouldContain("Görev tamamlandı");
        draft.Body.ShouldContain("Süre: 18 dakika");
        draft.Body.ShouldContain("Dosya: 12");
        draft.Body.ShouldContain("Test: 38/38");
        draft.Body.ShouldContain("Branch: main");
        draft.Body.ShouldContain("Commit: abc1234");
        draft.Tags.ShouldContain("white_check_mark");

        // Satır sonu platformdan bağımsız olmalı.
        draft.Body.ShouldNotContain("\r");
        draft.Body.ShouldStartWith("Görev tamamlandı\nSüre:");
    }

    [Fact]
    public void Compose_hata_durumunda_dosya_satir_ve_mesaji_one_cikarir()
    {
        var task = new TaskRun
        {
            Title = "Build",
            Project = "Cosmalyze",
            ErrorFile = "CustomerService.cs",
            ErrorLine = 284,
            ErrorMessage = "NullReferenceException",
            StartedAt = Start,
            LastHeartbeatAt = Start,
        };

        task.ApplyStatus(TaskRunStatus.Failed, Start.AddMinutes(3));

        var draft = _composer.Compose(task, TaskRunStatus.BuildRunning);

        draft.Title.ShouldBe("🔴 Cosmalyze · Build");
        draft.Body.ShouldContain("Görev başarısız");
        draft.Body.ShouldContain("CustomerService.cs:284");
        draft.Body.ShouldContain("NullReferenceException");
        draft.Tags.ShouldContain("rotating_light");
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
        body.ShouldContain("Token: 184.5k");
        body.ShouldContain("Bugün: 1.2M · 7 gün: 12.1M");
    }

    [Fact]
    public void Compose_token_ozeti_verilmezse_toplam_satirini_yazmaz()
    {
        var body = _composer.Compose(CompletedTaskWithTokens(), TaskRunStatus.Running).Body;

        body.ShouldContain("Token: 184.5k");
        body.ShouldNotContain("Bugün:");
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

        body.ShouldContain("Usage");
        body.ShouldContain("Session (5hr) 26% Resets in 6m");
        body.ShouldContain("Weekly (7 day) 77% Resets in 5d 11h");
    }

    [Fact]
    public void Compose_usage_limitinde_sifirlanma_bilinmiyorsa_yalnizca_yuzdeyi_yazar()
    {
        var task = CompletedTaskWithTokens();
        task.MetadataJson = "{\"sessionLimitPercent\":\"3\",\"weeklyLimitPercent\":\"0\"}";

        var body = _composer.Compose(task, TaskRunStatus.Running).Body;

        body.ShouldContain("Session (5hr) 3%");
        body.ShouldContain("Weekly (7 day) 0%");
        body.ShouldNotContain("Resets in");
    }

    [Fact]
    public void Compose_gecmis_sifirlanma_anini_yazmaz()
    {
        var task = CompletedTaskWithTokens();
        var past = DateTimeOffset.UtcNow.AddMinutes(-30).ToString("o");
        task.MetadataJson = $"{{\"weeklyLimitPercent\":\"12\",\"weeklyResetsAt\":\"{past}\"}}";

        var body = _composer.Compose(task, TaskRunStatus.Running).Body;

        body.ShouldContain("Weekly (7 day) 12%");
        body.ShouldNotContain("Resets in");
    }
}
