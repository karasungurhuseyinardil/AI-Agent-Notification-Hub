using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AiTaskNotifier.Infrastructure.Notifications.Fcm;

/// <summary>
/// Servis hesabını okur ve Google'dan erişim belirteci almak için gereken imzalı isteği üretir.
/// </summary>
/// <remarks>
/// Google'ın istemci kütüphanesi yerine elle yazıldı: gereken tek şey bir JWT imzalamak ve
/// .NET bunu ek bağımlılık olmadan yapabiliyor.
/// </remarks>
public sealed class FcmCredentials
{
    private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";

    private readonly Lazy<ServiceAccount?> _account;

    /// <summary>Yeni bir <see cref="FcmCredentials"/> oluşturur.</summary>
    /// <param name="options">FCM ayarları.</param>
    /// <param name="logger">Günlükçü.</param>
    public FcmCredentials(IOptions<FcmOptions> options, ILogger<FcmCredentials> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _account = new Lazy<ServiceAccount?>(() => Load(options.Value, logger));
    }

    /// <summary>Geçerli bir servis hesabı tanımlı mı.</summary>
    public bool IsConfigured => _account.Value is not null;

    /// <summary>Firebase proje kimliği.</summary>
    public string? ProjectId => _account.Value?.ProjectId;

    /// <summary>Erişim belirtecinin alınacağı adres.</summary>
    public string? TokenUri => _account.Value?.TokenUri;

    /// <summary>Servis hesabıyla imzalanmış JWT üretir.</summary>
    /// <param name="now">Şu an.</param>
    /// <returns>İmzalı JWT.</returns>
    /// <exception cref="InvalidOperationException">Servis hesabı tanımlı değilse.</exception>
    public string CreateAssertion(DateTimeOffset now)
    {
        var account = _account.Value ?? throw new InvalidOperationException("FCM servis hesabı tanımlı değil.");

        var header = Encode("""{"alg":"RS256","typ":"JWT"}"""u8);
        var claims = Encode(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = account.ClientEmail,
            ["scope"] = Scope,
            ["aud"] = account.TokenUri,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.AddHours(1).ToUnixTimeSeconds(),
        }));

        var payload = $"{header}.{claims}";

        using var rsa = RSA.Create();
        rsa.ImportFromPem(account.PrivateKey);

        var signature = rsa.SignData(
            Encoding.ASCII.GetBytes(payload),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        return $"{payload}.{Encode(signature)}";
    }

    private static string Encode(ReadOnlySpan<byte> value) =>
        Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static ServiceAccount? Load(FcmOptions options, ILogger logger)
    {
        try
        {
            var raw = options.ServiceAccountJson;

            if (string.IsNullOrWhiteSpace(raw) && !string.IsNullOrWhiteSpace(options.ServiceAccountPath))
            {
                raw = File.ReadAllText(options.ServiceAccountPath);
            }

            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            // Barındırma panelleri çok satırlı değeri bozabiliyor; base64 tek satırda taşınır.
            if (!raw.TrimStart().StartsWith('{'))
            {
                raw = Encoding.UTF8.GetString(Convert.FromBase64String(raw.Trim()));
            }

            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;

            var account = new ServiceAccount(
                root.GetProperty("project_id").GetString()!,
                root.GetProperty("client_email").GetString()!,
                root.GetProperty("private_key").GetString()!,
                root.TryGetProperty("token_uri", out var uri) && uri.GetString() is { Length: > 0 } value
                    ? value
                    : "https://oauth2.googleapis.com/token");

            // Bozuk anahtar ilk bildirimde değil, burada anlaşılsın.
            using var rsa = RSA.Create();
            rsa.ImportFromPem(account.PrivateKey);

            return account;
        }
        catch (Exception exception) when (exception is IOException
                                              or UnauthorizedAccessException
                                              or FormatException
                                              or JsonException
                                              or KeyNotFoundException
                                              or ArgumentException
                                              or InvalidOperationException
                                              or CryptographicException)
        {
            // İçerik günlüğe yazılmaz: dosyada özel anahtar var.
            logger.LogError(
                "FCM servis hesabı okunamadı ({Reason}); mobil bildirimler kapalı.",
                exception.GetType().Name);

            return null;
        }
    }

    private sealed record ServiceAccount(string ProjectId, string ClientEmail, string PrivateKey, string TokenUri);
}
