namespace AiTaskNotifier.Api.Authentication;

/// <summary>
/// Panel oturumunun (çerez) sabitleri.
/// </summary>
public static class SessionAuthenticationDefaults
{
    /// <summary>Kimlik doğrulama şeması adı.</summary>
    public const string SchemeName = "Session";

    /// <summary>
    /// Oturum çerezinin adı. <c>__Host-</c> öneki tarayıcıya çerezin yalnızca HTTPS
    /// üzerinden, tek bir kökene ait ve kök yolda geçerli olduğunu garanti ettirir;
    /// alt alan adından yazılamaz.
    /// </summary>
    public const string CookieName = "__Host-atn.session";

    /// <summary>Aynı çerezin düz HTTP (yerel geliştirme) için kullanılan adı.</summary>
    public const string InsecureCookieName = "atn.session";
}
