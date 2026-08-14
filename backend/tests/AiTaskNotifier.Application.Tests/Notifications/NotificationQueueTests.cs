using AiTaskNotifier.Application.Abstractions.Dashboard;
using AiTaskNotifier.Application.Abstractions.Notifications;
using AiTaskNotifier.Application.Abstractions.Persistence;
using AiTaskNotifier.Application.Abstractions.Time;
using AiTaskNotifier.Application.Contracts.Dashboard;
using AiTaskNotifier.Application.Features.Notifications;
using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Notifications;

public sealed class NotificationQueueTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 3, 10, 0, 0, TimeSpan.Zero);

    private readonly INotificationChannelConfigRepository _channels =
        Substitute.For<INotificationChannelConfigRepository>();

    private readonly INotificationRepository _notifications = Substitute.For<INotificationRepository>();
    private readonly INotificationProviderResolver _providers = Substitute.For<INotificationProviderResolver>();
    private readonly ITokenUsageReader _tokenUsage = Substitute.For<ITokenUsageReader>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    private readonly List<NotificationRecord> _saved = [];

    public NotificationQueueTests()
    {
        _clock.UtcNow.Returns(Now);

        _tokenUsage
            .GetSummaryAsync(Arg.Any<TaskRun?>(), Arg.Any<CancellationToken>())
            .Returns(new TokenUsageSummary(TokenUsageTotals.Empty, TokenUsageTotals.Empty));

        _providers.Resolve(NotificationChannel.Ntfy).Returns(Substitute.For<INotificationProvider>());

        _notifications
            .When(repository => repository.AddAsync(Arg.Any<NotificationRecord>(), Arg.Any<CancellationToken>()))
            .Do(call => _saved.Add(call.Arg<NotificationRecord>()));
    }

    private NotificationQueue CreateQueue() => new(
        _channels,
        _notifications,
        _providers,
        new TaskNotificationComposer(),
        _tokenUsage,
        _clock,
        NullLogger<NotificationQueue>.Instance);

    private static TaskRun CreateTask(TaskRunStatus status)
    {
        var task = new TaskRun
        {
            Title = "Build",
            StartedAt = Now,
            LastHeartbeatAt = Now,
        };

        task.ApplyStatus(status, Now.AddMinutes(1));
        return task;
    }

    // İki okuma yolu da aynı kanalları verir: görev bildirimleri sahibe göre sorar,
    // serbest bildirimler isteğin kendi görüşüne güvenir.
    private void WithChannels(params NotificationChannelConfig[] configs)
    {
        _channels.GetEnabledAsync(Arg.Any<CancellationToken>()).Returns(configs);

        _channels
            .GetEnabledForOwnerAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(configs);
    }

    private static NotificationChannelConfig NtfyChannel(
        string? triggers = null,
        NotificationPriority minimum = NotificationPriority.Min) => new()
    {
        Channel = NotificationChannel.Ntfy,
        Name = "Telefon",
        IsEnabled = true,
        SettingsJson = """{"topic":"test"}""",
        TriggerStatuses = triggers,
        MinimumPriority = minimum,
    };

    [Fact]
    public async Task EnqueueForTask_varsayilan_kuralda_yalnizca_terminal_durumda_kuyruga_alir()
    {
        WithChannels(NtfyChannel());
        var queue = CreateQueue();

        var running = await queue.EnqueueForTaskAsync(CreateTask(TaskRunStatus.TestsRunning), null);
        running.ShouldBeEmpty();

        var succeeded = await queue.EnqueueForTaskAsync(CreateTask(TaskRunStatus.Succeeded), null);
        succeeded.Count.ShouldBe(1);
        succeeded[0].Channel.ShouldBe(NotificationChannel.Ntfy);
        succeeded[0].Status.ShouldBe(NotificationDeliveryStatus.Pending);
    }

    [Fact]
    public async Task EnqueueForTask_force_ile_ara_durumda_da_kuyruga_alir()
    {
        WithChannels(NtfyChannel());
        var queue = CreateQueue();

        var result = await queue.EnqueueForTaskAsync(CreateTask(TaskRunStatus.BuildRunning), null, force: true);

        result.Count.ShouldBe(1);
        _saved.Count.ShouldBe(1);
    }

    [Fact]
    public async Task EnqueueForTask_force_oncelik_esigini_asamaz()
    {
        // Claude Code hook'u her istemde notify ile bir "kuyruğa alındı" kaydı açıyor ve o
        // taslak Low öncelikli. Eşiği Default yapan kullanıcı başlangıç bildirimlerinden
        // kurtulmalı; force bunu da ezseydi ayarın hiçbir etkisi olmazdı.
        WithChannels(NtfyChannel(minimum: NotificationPriority.Default));
        var queue = CreateQueue();

        (await queue.EnqueueForTaskAsync(CreateTask(TaskRunStatus.Pending), null, force: true))
            .ShouldBeEmpty();

        // Biten görev Default öncelikli: eşiği geçer ve düşmeye devam eder.
        (await queue.EnqueueForTaskAsync(CreateTask(TaskRunStatus.Succeeded), null)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task EnqueueForTask_kanal_tetikleyicisi_tanimliysa_ona_uyar()
    {
        WithChannels(NtfyChannel(triggers: "BuildRunning,Failed"));
        var queue = CreateQueue();

        (await queue.EnqueueForTaskAsync(CreateTask(TaskRunStatus.BuildRunning), null)).Count.ShouldBe(1);
        (await queue.EnqueueForTaskAsync(CreateTask(TaskRunStatus.Succeeded), null)).ShouldBeEmpty();
    }

    [Fact]
    public async Task EnqueueForTask_saglayicisi_olmayan_kanali_atlar()
    {
        WithChannels(new NotificationChannelConfig
        {
            Channel = NotificationChannel.Telegram,
            Name = "Telegram",
            IsEnabled = true,
        });

        _providers.Resolve(NotificationChannel.Telegram).Returns((INotificationProvider?)null);

        var result = await CreateQueue().EnqueueForTaskAsync(CreateTask(TaskRunStatus.Succeeded), null);

        result.ShouldBeEmpty();
    }

    [Fact]
    public async Task EnqueueForTask_oncelik_esiginin_altini_gondermez()
    {
        // Ara durum taslağı Low öncelik üretir; eşik High olduğu için elenmeli.
        WithChannels(NtfyChannel(triggers: "TestsRunning", minimum: NotificationPriority.High));

        var result = await CreateQueue().EnqueueForTaskAsync(CreateTask(TaskRunStatus.TestsRunning), null);

        result.ShouldBeEmpty();
    }

    [Fact]
    public async Task Enqueue_serbest_bildirimi_kanal_kurallarina_bakmadan_yazar()
    {
        WithChannels(NtfyChannel(triggers: "Failed"));

        var draft = new NotificationDraft("Başlık", "Gövde", NotificationPriority.Default, ["bell"]);
        var result = await CreateQueue().EnqueueAsync(NotificationChannel.Ntfy, draft);

        result.Count.ShouldBe(1);
        result[0].Title.ShouldBe("Başlık");
        result[0].Tags.ShouldBe("bell");
        result[0].NextAttemptAt.ShouldBe(Now);
    }

    [Fact]
    public async Task Enqueue_kanal_filtresine_uymayan_yapilandirmalari_atlar()
    {
        WithChannels(NtfyChannel());

        var draft = new NotificationDraft("Başlık", "Gövde", NotificationPriority.Default, []);
        var result = await CreateQueue().EnqueueAsync(NotificationChannel.Discord, draft);

        result.ShouldBeEmpty();
    }
}
