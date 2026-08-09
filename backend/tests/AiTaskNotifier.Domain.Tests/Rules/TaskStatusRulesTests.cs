using AiTaskNotifier.Domain.Enums;
using AiTaskNotifier.Domain.Rules;
using Shouldly;

namespace AiTaskNotifier.Domain.Tests.Rules;

public sealed class TaskStatusRulesTests
{
    [Theory]
    [InlineData(TaskRunStatus.Succeeded)]
    [InlineData(TaskRunStatus.Failed)]
    [InlineData(TaskRunStatus.Cancelled)]
    [InlineData(TaskRunStatus.TimedOut)]
    public void IsTerminal_terminal_durumlar_icin_true_doner(TaskRunStatus status) =>
        TaskStatusRules.IsTerminal(status).ShouldBeTrue();

    [Theory]
    [InlineData(TaskRunStatus.Pending)]
    [InlineData(TaskRunStatus.Running)]
    [InlineData(TaskRunStatus.Waiting)]
    [InlineData(TaskRunStatus.BuildRunning)]
    [InlineData(TaskRunStatus.TestsRunning)]
    public void IsTerminal_devam_eden_durumlar_icin_false_doner(TaskRunStatus status) =>
        TaskStatusRules.IsTerminal(status).ShouldBeFalse();

    [Theory]
    [InlineData(TaskRunStatus.Succeeded, TaskRunStatus.Running)]
    [InlineData(TaskRunStatus.Failed, TaskRunStatus.Succeeded)]
    [InlineData(TaskRunStatus.Cancelled, TaskRunStatus.TestsRunning)]
    [InlineData(TaskRunStatus.TimedOut, TaskRunStatus.Failed)]
    public void CanTransition_terminal_durumdan_cikisa_izin_vermez(TaskRunStatus from, TaskRunStatus to) =>
        TaskStatusRules.CanTransition(from, to).ShouldBeFalse();

    [Theory]
    [InlineData(TaskRunStatus.Running)]
    [InlineData(TaskRunStatus.TestsRunning)]
    [InlineData(TaskRunStatus.Waiting)]
    public void CanTransition_pending_durumuna_geri_donmeye_izin_vermez(TaskRunStatus from) =>
        TaskStatusRules.CanTransition(from, TaskRunStatus.Pending).ShouldBeFalse();

    [Theory]
    [InlineData(TaskRunStatus.Pending, TaskRunStatus.Running)]
    [InlineData(TaskRunStatus.Running, TaskRunStatus.BuildRunning)]
    [InlineData(TaskRunStatus.BuildRunning, TaskRunStatus.TestsRunning)]
    [InlineData(TaskRunStatus.TestsRunning, TaskRunStatus.Succeeded)]
    [InlineData(TaskRunStatus.Waiting, TaskRunStatus.Running)]
    public void CanTransition_ileri_yonlu_gecislere_izin_verir(TaskRunStatus from, TaskRunStatus to) =>
        TaskStatusRules.CanTransition(from, to).ShouldBeTrue();

    [Theory]
    [InlineData(TaskRunStatus.Running)]
    [InlineData(TaskRunStatus.Succeeded)]
    public void CanTransition_ayni_duruma_gecis_idempotenttir(TaskRunStatus status) =>
        TaskStatusRules.CanTransition(status, status).ShouldBeTrue();

    [Fact]
    public void IsFailure_yalnizca_hata_ve_zaman_asimi_icin_true_doner()
    {
        TaskStatusRules.IsFailure(TaskRunStatus.Failed).ShouldBeTrue();
        TaskStatusRules.IsFailure(TaskRunStatus.TimedOut).ShouldBeTrue();
        TaskStatusRules.IsFailure(TaskRunStatus.Cancelled).ShouldBeFalse();
        TaskStatusRules.IsFailure(TaskRunStatus.Succeeded).ShouldBeFalse();
    }
}
