using System.Text.Json.Nodes;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Application.Common.Exceptions;
using Shouldly;

namespace AiTaskNotifier.Application.Tests.Common;

public sealed class ClaudeSettingsMergerTests
{
    private const string Command = @"powershell -NoProfile -File ""C:\atn\agent-scripts\claude\atn-hook.ps1""";

    [Fact]
    public void Bos_dosyaya_butun_olaylari_ekler()
    {
        var (json, changed) = ClaudeSettingsMerger.AddHooks(null, Command);

        changed.ShouldBeTrue();

        var hooks = JsonNode.Parse(json)!["hooks"]!.AsObject();
        hooks.Count.ShouldBe(ClaudeSettingsMerger.Events.Length);

        foreach (var name in ClaudeSettingsMerger.Events)
        {
            var entry = hooks[name]!.AsArray()[0]!["hooks"]!.AsArray()[0]!;
            entry["command"]!.GetValue<string>().ShouldBe(Command);
            (entry["async"]?.GetValue<bool>() ?? false).ShouldBe(name != "Interrupt");
        }
    }

    [Fact]
    public void Kullanicinin_kendi_ayarlarina_dokunmaz()
    {
        var existing = """
        {
          "model": "opus",
          "permissions": { "allow": ["Bash(git status)"] },
          "hooks": {
            "SessionEnd": [ { "hooks": [ { "type": "command", "command": "echo bitti" } ] } ]
          }
        }
        """;

        var (json, changed) = ClaudeSettingsMerger.AddHooks(existing, Command);

        changed.ShouldBeTrue();

        var root = JsonNode.Parse(json)!;
        root["model"]!.GetValue<string>().ShouldBe("opus");
        root["permissions"]!["allow"]!.AsArray().Count.ShouldBe(1);

        // Kullanıcının kendi hook'u yerinde kalmalı.
        root["hooks"]!["SessionEnd"]!.AsArray()[0]!["hooks"]!.AsArray()[0]!["command"]!
            .GetValue<string>().ShouldBe("echo bitti");

        root["hooks"]!["Stop"]!.AsArray().Count.ShouldBe(1);
    }

    [Fact]
    public void Ikinci_calistirma_hooku_tekrar_eklemez()
    {
        var (first, _) = ClaudeSettingsMerger.AddHooks(null, Command);
        var (second, changed) = ClaudeSettingsMerger.AddHooks(first, Command);

        // Kurulumu iki kez çalıştırmak her istem için iki görev açardı.
        changed.ShouldBeFalse();
        second.ShouldBe(first);
    }

    [Fact]
    public void Yol_degisse_bile_mevcut_atn_hooku_kopyalanmaz()
    {
        var (first, _) = ClaudeSettingsMerger.AddHooks(null, Command);
        var (_, changed) = ClaudeSettingsMerger.AddHooks(first, @"pwsh -File ""D:\baska\atn-hook.ps1""");

        // Aynı hook iki farklı yoldan kayıtlıysa bildirimler ikişer gelir; taşınmış kurulumu
        // kullanıcının kendisi düzeltmeli.
        changed.ShouldBeFalse();
    }

    [Fact]
    public void Bozuk_dosyayi_duzeltmeye_calismaz()
    {
        Should.Throw<BadRequestException>(() => ClaudeSettingsMerger.AddHooks("{ bozuk", Command));
    }

    [Fact]
    public void Hooks_alani_yanlis_tipteyse_yeniden_kurar()
    {
        var (json, changed) = ClaudeSettingsMerger.AddHooks("""{ "hooks": "yanlis" }""", Command);

        changed.ShouldBeTrue();
        JsonNode.Parse(json)!["hooks"]!.AsObject().Count.ShouldBe(ClaudeSettingsMerger.Events.Length);
    }
}
