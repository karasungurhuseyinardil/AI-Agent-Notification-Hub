using System.Security.Cryptography;
using System.Text;
using AiTaskNotifier.Application.Abstractions.Security;

namespace AiTaskNotifier.Infrastructure.Security;

/// <summary>
/// API anahtarı üretici ve hash'leyici.
/// <para>
/// Anahtarlar 256 bit kriptografik rastgelelikten üretildiği için parola hash'lerinin
/// aksine yavaşlatma (bcrypt/argon2) gerekmez; sözlük saldırısı için tahmin edilebilir
/// bir giriş uzayı yoktur. Doğrulama her istekte çalıştığından SHA-256 doğru dengedir.
/// </para>
/// </summary>
public sealed class ApiKeyHasher : IApiKeyHasher
{
    /// <summary>Üretilen anahtarların öneki.</summary>
    public const string Prefix = "atn_";

    private const int RandomByteCount = 32;

    /// <inheritdoc />
    public string GenerateKey()
    {
        var bytes = RandomNumberGenerator.GetBytes(RandomByteCount);

        // URL ve başlık güvenli olsun diye Base64Url; dolgu karakteri yok.
        var encoded = Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        return Prefix + encoded;
    }

    /// <inheritdoc />
    public string Hash(string rawKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawKey);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        return Convert.ToBase64String(bytes);
    }
}
