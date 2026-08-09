using System.Globalization;
using System.Security.Cryptography;
using AiTaskNotifier.Application.Abstractions.Security;

namespace AiTaskNotifier.Infrastructure.Security;

/// <summary>
/// PBKDF2-HMAC-SHA256 parola türetici.
/// <para>
/// API anahtarlarının aksine parolalar tahmin edilebilir bir uzaydan gelir; hızlı bir
/// özet (SHA-256) sızan veritabanında saniyeler içinde kırılırdı. Yavaşlatma bu yüzden
/// zorunlu. Argon2id daha iyi olurdu ama üçüncü parti paket gerektiriyor; PBKDF2 .NET
/// içinde geliyor ve OWASP'ın 600.000 tur önerisiyle bu kullanım için yeterli.
/// </para>
/// <para>
/// Saklanan biçim: <c>pbkdf2-sha256$&lt;tur&gt;$&lt;tuz-b64&gt;$&lt;hash-b64&gt;</c>.
/// Tur sayısı hash'in içinde durduğu için ileride artırıldığında eski parolalar
/// doğrulanmaya devam eder.
/// </para>
/// </summary>
public sealed class PasswordHasher : IPasswordHasher
{
    private const string Algorithm = "pbkdf2-sha256";
    private const int Iterations = 600_000;
    private const int SaltByteCount = 16;
    private const int HashByteCount = 32;
    private const char FieldSeparator = '$';

    /// <inheritdoc />
    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var salt = RandomNumberGenerator.GetBytes(SaltByteCount);
        var hash = Derive(password, salt, Iterations);

        return string.Join(
            FieldSeparator,
            Algorithm,
            Iterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
    }

    /// <inheritdoc />
    public bool Verify(string password, string encodedHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(encodedHash))
        {
            return false;
        }

        var parts = encodedHash.Split(FieldSeparator);

        if (parts.Length != 4 || !string.Equals(parts[0], Algorithm, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var iterations)
            || iterations <= 0)
        {
            return false;
        }

        byte[] salt;
        byte[] expected;

        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        var actual = Derive(password, salt, iterations, expected.Length);

        // Sabit süreli karşılaştırma: eşleşmeyen ilk bayta göre erken çıkmak, doğru
        // parolanın ilk karakterlerini zamanlamayla sızdırırdı.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static byte[] Derive(string password, byte[] salt, int iterations, int length = HashByteCount) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, length);
}
