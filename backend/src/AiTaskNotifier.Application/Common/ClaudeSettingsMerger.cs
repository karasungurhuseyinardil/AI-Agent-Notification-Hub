using System.Text.Json;
using System.Text.Json.Nodes;

namespace AiTaskNotifier.Application.Common;

/// <summary>
/// Claude Code'un <c>settings.json</c> dosyasına ATN hook'larını ekler.
/// </summary>
/// <remarks>
/// Dosya kullanıcının kendi yapılandırmasıdır: başka hook'lar, izin kuralları ve model
/// ayarları içerebilir. Bu yüzden dosya baştan yazılmaz, ayrıştırılıp yalnızca eksik olan
/// ATN girdileri eklenir. Aynı komut zaten kayıtlıysa hiçbir şey yapılmaz — kurulumu iki kez
/// çalıştırmak hook'u iki kez tetiklerdi ve her istem için iki görev açılırdı.
/// </remarks>
public static class ClaudeSettingsMerger
{
    /// <summary>Hook'un bağlanacağı olaylar. Prompt kipi bunlarla çalışır.</summary>
    public static readonly string[] Events = ["UserPromptSubmit", "Notification", "Stop", "StopFailure", "Interrupt"];

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Var olan içeriğe ATN hook'larını ekler.
    /// </summary>
    /// <param name="existingJson">Dosyanın şu anki içeriği; dosya yoksa <see langword="null"/>.</param>
    /// <param name="command">Hook komutu (tam komut satırı).</param>
    /// <returns>
    /// Yazılacak yeni içerik ve değişiklik olup olmadığı. Değişiklik yoksa çağıran dosyaya
    /// hiç dokunmamalı.
    /// </returns>
    /// <exception cref="Exceptions.BadRequestException">İçerik geçerli JSON değilse.</exception>
    public static (string Json, bool Changed) AddHooks(string? existingJson, string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        var root = Parse(existingJson);
        var changed = false;

        if (root["hooks"] is not JsonObject hooks)
        {
            hooks = [];
            root["hooks"] = hooks;
            changed = true;
        }

        foreach (var eventName in Events)
        {
            if (hooks[eventName] is not JsonArray matchers)
            {
                matchers = [];
                hooks[eventName] = matchers;
                changed = true;
            }

            if (ContainsCommand(matchers, command))
            {
                continue;
            }

            var entry = new JsonObject { ["type"] = "command", ["command"] = command };

            // Claude Code hook'un bitmesini beklemesin. Interrupt'ta bu ayar yok sayılıyor.
            if (eventName != "Interrupt")
            {
                entry["async"] = true;
            }

            matchers.Add(new JsonObject { ["hooks"] = new JsonArray(entry) });

            changed = true;
        }

        return (root.ToJsonString(WriteOptions), changed);
    }

    /// <summary>Verilen komutun bu olayda zaten kayıtlı olup olmadığını söyler.</summary>
    private static bool ContainsCommand(JsonArray matchers, string command)
    {
        foreach (var matcher in matchers)
        {
            if (matcher?["hooks"] is not JsonArray entries)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry?["command"]?.GetValue<string>() is { } existing
                    && existing.Contains("atn-hook", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static JsonObject Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonNode.Parse(json) as JsonObject ?? [];
        }
        catch (JsonException exception)
        {
            // Bozuk dosyayı düzeltmeye çalışmak, kullanıcının yapılandırmasını sessizce
            // çöpe atmak olurdu; çağıran yedek alıp kullanıcıya haber vermeli.
            throw new Exceptions.BadRequestException(
                $"Claude ayar dosyası geçerli JSON değil: {exception.Message}");
        }
    }
}
