using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Domain.Enums;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Common;

public sealed class EnumParserTests
{
    [Theory]
    [InlineData("TestsRunning")]
    [InlineData("testsrunning")]
    [InlineData("tests_running")]
    [InlineData("tests-running")]
    [InlineData("TESTS RUNNING")]
    [InlineData("  Tests Running  ")]
    public void TryParse_ayirici_ve_harf_buyuklugunu_yok_sayar(string input)
    {
        EnumParser.TryParse<TaskRunStatus>(input, out var status).ShouldBeTrue();
        status.ShouldBe(TaskRunStatus.TestsRunning);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("bilinmeyen")]
    public void TryParse_cozulemeyen_degerler_icin_false_doner(string? input) =>
        EnumParser.TryParse<TaskRunStatus>(input, out _).ShouldBeFalse();

    [Fact]
    public void ParseOrDefault_cozemezse_varsayilana_duser() =>
        EnumParser.ParseOrDefault("yok", TaskKind.Other).ShouldBe(TaskKind.Other);

    [Fact]
    public void ParseOrDefault_cozebilirse_degeri_doner() =>
        EnumParser.ParseOrDefault("bug_fix", TaskKind.Other).ShouldBe(TaskKind.BugFix);
}
