using System.Text.RegularExpressions;

namespace AiTaskNotifier.Application.Features.Dashboard;

/// <summary>
/// Hata metnini gruplanabilir bir imzaya indirger.
/// <para>
/// Ham mesajla gruplamak işe yaramıyor: aynı hata her seferinde farklı dosya yolu, satır
/// numarası ve kimlik taşıdığı için her kayıt kendi başına bir grup olur ve "en sık hata"
/// listesi bir kere görülmüş yüz satıra dönerdi.
/// </para>
/// </summary>
public static class ErrorClassifier
{
    /// <summary>Mesajın hiç bulunmadığı ya da boş olduğu durumun etiketi.</summary>
    public const string Unknown = "Bilinmeyen hata";

    /// <summary>Örnek mesajın bildirimde/panelde kırpıldığı uzunluk.</summary>
    private const int SampleLength = 160;

    // "System.NullReferenceException", "SqliteException", "TimeoutError" gibi tip adları.
    // İmza olarak en değerli parça bu: aynı sınıftan hatalar tek satırda toplanır.
    private static readonly Regex TypeName = new(
        @"\b(?<name>[A-Z][A-Za-z0-9_]*(?:Exception|Error))\b",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        TimeSpan.FromMilliseconds(100));

    // Değişken parçalar: sayılar, GUID'ler, tırnaklı değerler ve yollar. İmzada kalırlarsa
    // aynı hata iki farklı gruba düşer.
    private static readonly Regex Guid = new(
        @"\b[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}\b",
        RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    private static readonly Regex Path = new(
        @"(?:[A-Za-z]:\\|/)[^\s'""]+",
        RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    private static readonly Regex Number = new(
        @"\b\d+\b",
        RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    private static readonly Regex Whitespace = new(
        @"\s+",
        RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    /// <summary>Hata mesajından gruplama imzası üretir.</summary>
    /// <param name="message">Ham hata mesajı.</param>
    public static string Classify(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return Unknown;
        }

        // Yığın izi ekli mesajlarda ilk satır hatayı, kalanı çağrı zincirini anlatır.
        var firstLine = message.ReplaceLineEndings("\n").Split('\n')[0].Trim();

        if (firstLine.Length == 0)
        {
            return Unknown;
        }

        var typeMatch = TypeName.Match(firstLine);

        if (typeMatch.Success)
        {
            // Ad alanı düşürülür: "System.IO.IOException" ile "IOException" aynı gruptur.
            var name = typeMatch.Groups["name"].Value;
            var separator = name.LastIndexOf('.');

            return separator >= 0 ? name[(separator + 1)..] : name;
        }

        var normalized = Path.Replace(firstLine, "<yol>");
        normalized = Guid.Replace(normalized, "<kimlik>");
        normalized = Number.Replace(normalized, "<n>");
        normalized = Whitespace.Replace(normalized, " ").Trim();

        return normalized.Length == 0 ? Unknown : Truncate(normalized, 80);
    }

    /// <summary>Panelde gösterilecek örnek mesajı tek satıra indirip kırpar.</summary>
    /// <param name="message">Ham hata mesajı.</param>
    public static string Sample(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return string.Empty;
        }

        var single = Whitespace.Replace(message.ReplaceLineEndings(" "), " ").Trim();
        return Truncate(single, SampleLength);
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : string.Concat(value.AsSpan(0, max - 1).TrimEnd(), "…");
}
