using AiTaskNotifier.Domain.Entities;
using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Domain.Exceptions;
using Shouldly;

namespace AiTaskNotifier.Domain.Tests.Entities;

public sealed class TaskRunTests
{
    private static readonly DateTimeOffset Start = new(2026, 8, 3, 10, 0, 0, TimeSpan.Zero);

    private static TaskRun CreateTask() => new()
    {
        Title = "Build",
        StartedAt = Start,
        LastHeartbeatAt = Start,
    };

    [Fact]
    public void ApplyStatus_gecis_kaydi_uretir()
    {
        var task = CreateTask();

        var history = task.ApplyStatus(TaskRunStatus.Running, Start.AddSeconds(5), "başladı");

        history.ShouldNotBeNull();
        history.FromStatus.ShouldBe(TaskRunStatus.Pending);
        history.ToStatus.ShouldBe(TaskRunStatus.Running);
        history.Note.ShouldBe("başladı");
        task.Status.ShouldBe(TaskRunStatus.Running);
        task.StatusHistory.Count.ShouldBe(1);
    }

    [Fact]
    public void ApplyStatus_ayni_duruma_gecis_kayit_uretmez()
    {
        var task = CreateTask();
        task.ApplyStatus(TaskRunStatus.Running, Start.AddSeconds(1));

        var second = task.ApplyStatus(TaskRunStatus.Running, Start.AddSeconds(2));

        second.ShouldBeNull();
        task.StatusHistory.Count.ShouldBe(1);
    }

    [Fact]
    public void ApplyStatus_ayni_duruma_gecis_yasam_sinyalini_tazeler()
    {
        var task = CreateTask();
        task.ApplyStatus(TaskRunStatus.Running, Start.AddSeconds(1));

        task.ApplyStatus(TaskRunStatus.Running, Start.AddSeconds(30));

        task.LastHeartbeatAt.ShouldBe(Start.AddSeconds(30));
    }

    [Fact]
    public void ApplyStatus_terminal_duruma_gecince_sure_hesaplar()
    {
        var task = CreateTask();
        task.ApplyStatus(TaskRunStatus.Running, Start);

        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(18));

        task.CompletedAt.ShouldBe(Start.AddMinutes(18));
        task.DurationMs.ShouldBe((long)TimeSpan.FromMinutes(18).TotalMilliseconds);
        task.IsTerminal.ShouldBeTrue();
    }

    [Fact]
    public void ApplyStatus_terminal_durumdan_cikisa_izin_vermez()
    {
        var task = CreateTask();
        task.ApplyStatus(TaskRunStatus.Succeeded, Start.AddMinutes(1));

        var exception = Should.Throw<InvalidStatusTransitionException>(
            () => task.ApplyStatus(TaskRunStatus.Running, Start.AddMinutes(2)));

        exception.From.ShouldBe(TaskRunStatus.Succeeded);
        exception.To.ShouldBe(TaskRunStatus.Running);
        task.Status.ShouldBe(TaskRunStatus.Succeeded);
    }

    [Fact]
    public void ApplyStatus_onceki_durumda_gecen_sureyi_olcer()
    {
        var task = CreateTask();
        task.ApplyStatus(TaskRunStatus.Running, Start);

        var history = task.ApplyStatus(TaskRunStatus.TestsRunning, Start.AddMinutes(4));

        history.ShouldNotBeNull();
        history.DurationInPreviousStatusMs.ShouldBe((long)TimeSpan.FromMinutes(4).TotalMilliseconds);
    }

    [Fact]
    public void AddLog_kaydi_ekler_ve_yasam_sinyalini_tazeler()
    {
        var task = CreateTask();

        var log = task.AddLog(TaskLogLevel.Warning, "yavaş", Start.AddMinutes(2), "build");

        log.TaskRunId.ShouldBe(task.Id);
        log.Level.ShouldBe(TaskLogLevel.Warning);
        log.Source.ShouldBe("build");
        task.Logs.Count.ShouldBe(1);
        task.LastHeartbeatAt.ShouldBe(Start.AddMinutes(2));
    }
}
