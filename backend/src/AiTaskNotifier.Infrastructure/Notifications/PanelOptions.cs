namespace AiTaskNotifier.Infrastructure.Notifications;

/// <summary>
/// Panelin dışarıdan görünen adresi. Bildirimlerdeki "görev ayrıntısına git" bağlantısı
/// buradan kurulur.
/// </summary>
public sealed class PanelOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Panel";

    /// <summary>
    /// Panelin kök adresi (ör. <c>https://ad.onrender.com</c> ya da
    /// <c>http://localhost:5130</c>). Boşsa bildirimlere bağlantı eklenmez.
    /// </summary>
    /// <remarks>
    /// Boş bırakıldığında <c>Email:AppBaseUrl</c> kullanılır: parola sıfırlama bağlantısı
    /// zaten aynı adresi gösteriyor, aynı değeri iki kez yazdırmanın anlamı yok.
    /// </remarks>
    public string? BaseUrl { get; set; }
}
