using System.Text.RegularExpressions;

namespace AiTaskNotifier.Application.Common;

/// <summary>
/// Görev metinlerindeki parola, anahtar ve belirteçleri maskeler.
/// </summary>
/// <remarks>
/// Hook'lar kullanıcının istemini olduğu gibi görev başlığına ve açıklamasına yazıyor;
/// başlık da bildirimle üçüncü taraf sunuculara (ntfy, Slack, FCM) gidiyor. İsteme
/// yapıştırılan bir anahtar böylece veritabanına ve telefona sızıyordu. Maskeleme
/// sunucuda yapılır ki hangi istemci yazarsa yazsın aynı kural işlesin.
/// <para>
/// En iyi çabadır, güvence değildir: biçimi tanınmayan kısa bir parola yakalanmaz.
/// Commit özeti, GUID ve dosya yolu gibi sık geçen uzun değerlere dokunulmaz.
/// </para>
/// </remarks>
public static class SecretRedactor
{
    /// <summary>Sırrın yerine yazılan metin.</summary>
    public const string Mask = "[gizlendi]";

    private const RegexOptions Options = RegexOptions.CultureInvariant;

    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(250);

    // END satırı aranır ama şart değildir: başlık kısaltılırken kesilmiş olabilir.
    private static readonly Regex PrivateKey = new(
        @"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|\z)", Options, Timeout);

    private static readonly Regex KnownToken = new(
        @"(?<![A-Za-z0-9])(?:" +
        @"gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|glpat-[A-Za-z0-9_-]{16,}" +
        @"|sk-[A-Za-z0-9_-]{20,}|xox[abprs]-[A-Za-z0-9-]{10,}|xkeysib-[A-Za-z0-9-]{20,}" +
        @"|A(?:KIA|SIA)[A-Z0-9]{16}|AIza[A-Za-z0-9_-]{30,}|\d{8,10}:AA[A-Za-z0-9_-]{30,}" +
        @"|atn_[A-Za-z0-9_-]{40,}|eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]*)",
        Options, Timeout);

    // https://kullanici:parola@sunucu
    private static readonly Regex UrlPassword = new(
        @"(?<=://[^\s:/@]{0,100}:)[^\s/@]+(?=@)", Options, Timeout);

    // parola=..., "apiKey": "...". Değer harf ve rakam içermeli: "token: kullanılmadı" kalsın.
    private static readonly Regex Assignment = new(
        @"(?<=(?:password|passwd|pwd|parola|şifre|sifre|secret|token|api[_-]?key)[""']?\s{0,3}[:=]\s{0,3}[""']?)" +
        @"(?![$<{\[])(?=[^\s""';,]*\d)(?=[^\s""';,]*\p{L})[^\s""';,]{8,}",
        Options | RegexOptions.IgnoreCase, Timeout);

    // Base64 ya da rastgele uzun dize. Adreslerin içi atlanır: belge kimlikleri sır değildir.
    private static readonly Regex Blob = new(
        @"(?<![A-Za-z0-9+/_=-])(?<!https?://\S*)[A-Za-z0-9+/_-]{40,}={0,2}", Options, Timeout);

    /// <summary>Metindeki sırları <see cref="Mask"/> ile değiştirir.</summary>
    /// <param name="text">Kullanıcıdan ya da agent'tan gelen metin.</param>
    /// <returns>Maskelenmiş metin; sır yoksa aynı metin.</returns>
    public static string? Redact(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        try
        {
            var result = PrivateKey.Replace(text, Mask);
            result = KnownToken.Replace(result, Mask);
            result = UrlPassword.Replace(result, MaskValue);
            result = Assignment.Replace(result, MaskValue);
            return Blob.Replace(result, match => LooksRandom(match.Value) ? Mask : match.Value);
        }
        catch (RegexMatchTimeoutException)
        {
            // Denetlenemeyen metni olduğu gibi yaymak yerine tamamı gizlenir.
            return Mask;
        }
    }

    /// <summary>Sözlükteki değerleri maskeler, anahtarlara dokunmaz.</summary>
    /// <param name="values">Görev metadata'sı.</param>
    public static Dictionary<string, string>? Redact(IReadOnlyDictionary<string, string>? values) =>
        values?.ToDictionary(pair => pair.Key, pair => Redact(pair.Value)!);

    // Sütun sınırına dayanmış metin taşmasın diye maske, yerine geçtiği değerden uzun olmaz.
    private static string MaskValue(Match match) =>
        match.Length >= Mask.Length ? Mask : "***"[..Math.Min(3, match.Length)];

    // Rastgele dizede karakter türü neredeyse her adımda değişir. Dosya yolları ve
    // DeveHörgüçlü adlar uzun küçük harf dizilerinden oluşur; onaltılık özetlerde ise
    // büyük ve küçük harf karışmaz.
    private static bool LooksRandom(string value)
    {
        var letters = value.Where(char.IsAsciiLetterOrDigit).ToArray();

        if (!letters.Any(char.IsAsciiLetterUpper)
            || !letters.Any(char.IsAsciiLetterLower)
            || letters.Count(char.IsAsciiDigit) < 3)
        {
            return false;
        }

        var changes = letters.Zip(letters.Skip(1)).Count(pair => Kind(pair.First) != Kind(pair.Second));

        return changes >= letters.Length * 0.45;
    }

    private static int Kind(char c) =>
        char.IsAsciiLetterLower(c) ? 0 : char.IsAsciiLetterUpper(c) ? 1 : 2;
}
