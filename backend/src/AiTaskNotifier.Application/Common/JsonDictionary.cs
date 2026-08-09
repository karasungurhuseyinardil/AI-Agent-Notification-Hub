using System.Text.Json;

namespace AiTaskNotifier.Application.Common;

/// <summary>
/// Şemaya bağlanmayan anahtar/değer verisini JSON metnine ve geri çevirir.
/// Şema değişikliği gerektirmeden ek alan taşımak için kullanılır.
/// </summary>
public static class JsonDictionary
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Sözlüğü JSON metnine çevirir. Boş sözlük <see langword="null"/> döner.</summary>
    /// <param name="values">Kaynak sözlük.</param>
    public static string? Serialize(IReadOnlyDictionary<string, string>? values) =>
        values is null || values.Count == 0
            ? null
            : JsonSerializer.Serialize(values, Options);

    /// <summary>JSON metnini sözlüğe çevirir. Bozuk içerik boş sözlük döner.</summary>
    /// <param name="json">Kaynak JSON.</param>
    public static IReadOnlyDictionary<string, string> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, Options)
                   ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>();
        }
    }
}
