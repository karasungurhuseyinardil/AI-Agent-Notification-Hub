namespace AiTaskNotifier.Api.Authentication;

/// <summary>
/// API anahtarı kimlik doğrulamasının sabitleri.
/// </summary>
public static class ApiKeyAuthenticationDefaults
{
    /// <summary>Kimlik doğrulama şeması adı.</summary>
    public const string SchemeName = "ApiKey";

    /// <summary>Anahtarın taşındığı varsayılan başlık.</summary>
    public const string DefaultHeaderName = "X-Api-Key";

    /// <summary>Yetki kümesini taşıyan talep (claim) türü.</summary>
    public const string ScopeClaimType = "atn:scope";

    /// <summary>Anahtar kimliğini taşıyan talep türü.</summary>
    public const string ApiKeyIdClaimType = "atn:apikeyid";
}
