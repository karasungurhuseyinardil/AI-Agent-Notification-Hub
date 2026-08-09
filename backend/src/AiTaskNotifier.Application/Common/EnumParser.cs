using System.Diagnostics.CodeAnalysis;

namespace AiTaskNotifier.Application.Common;

/// <summary>
/// Agent'lardan gelen serbest biçimli enum adlarını hoşgörülü çözer.
/// "tests_running", "TESTS RUNNING", "tests-running" hepsi <c>TestsRunning</c> olur.
/// Bu, "tek satır curl" hedefinin doğrudan bir sonucudur.
/// </summary>
public static class EnumParser
{
    /// <summary>Ayırıcıları ve harf büyüklüğünü göz ardı ederek enum çözmeye çalışır.</summary>
    /// <typeparam name="TEnum">Hedef enum türü.</typeparam>
    /// <param name="value">Çözülecek metin.</param>
    /// <param name="result">Çözülen değer.</param>
    /// <returns>Çözüm başarılıysa <see langword="true"/>.</returns>
    public static bool TryParse<TEnum>(string? value, [NotNullWhen(true)] out TEnum result)
        where TEnum : struct, Enum
    {
        result = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = Normalize(value);

        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (Normalize(candidate.ToString()) == normalized)
            {
                result = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>Çözemezse verilen varsayılana düşer.</summary>
    /// <typeparam name="TEnum">Hedef enum türü.</typeparam>
    /// <param name="value">Çözülecek metin.</param>
    /// <param name="fallback">Varsayılan değer.</param>
    public static TEnum ParseOrDefault<TEnum>(string? value, TEnum fallback)
        where TEnum : struct, Enum =>
        TryParse<TEnum>(value, out var parsed) ? parsed : fallback;

    private static string Normalize(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];
        var length = 0;

        foreach (var character in value)
        {
            if (char.IsLetterOrDigit(character))
            {
                buffer[length++] = char.ToUpperInvariant(character);
            }
        }

        return new string(buffer[..length]);
    }
}
