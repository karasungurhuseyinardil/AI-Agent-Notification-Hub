using Microsoft.AspNetCore.Authentication;

namespace AiTaskNotifier.Api.Authentication;

/// <summary>
/// API anahtarı şemasının seçenekleri.
/// </summary>
public sealed class ApiKeyAuthenticationOptions : AuthenticationSchemeOptions
{
    /// <summary>Anahtarın okunacağı başlık adı.</summary>
    public string HeaderName { get; set; } = ApiKeyAuthenticationDefaults.DefaultHeaderName;
}
