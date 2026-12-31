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

    /// <summary>
    /// İsteğin ait olduğu kullanıcıyı taşıyan talep türü. İki şema da bunu yazar:
    /// oturumda giriş yapan kişi, API anahtarında anahtarın sahibi.
    /// <c>NameIdentifier</c> kullanılamaz — anahtar şemasında o talep anahtarın kendi
    /// kimliğidir ve sahibiyle karıştırılırsa yalıtım filtresi hiçbir kaydı eşleştiremez.
    /// </summary>
    public const string UserIdClaimType = "atn:userid";

    /// <summary>Kullanıcının rolünü taşıyan talep türü.</summary>
    public const string RoleClaimType = "atn:role";

    /// <summary>
    /// Oturum geçerlilik damgası. Parola değiştiğinde ya da sıfırlandığında farklılaşır;
    /// çerez her istekte bununla sınanarak eski oturumların anında düşmesi sağlanır.
    /// </summary>
    public const string SessionStampClaimType = "atn:stamp";
}
