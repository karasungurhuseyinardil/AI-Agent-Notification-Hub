namespace AiTaskNotifier.Infrastructure.Pricing;

/// <summary>
/// Model başına token fiyatları. Değerler milyon token başına USD'dir.
/// <para>
/// Varsayılan tablo kodda durur: taşınabilir kurulumu açan kimse fiyat girmek zorunda
/// kalmasın. <c>Pricing:Models</c> altına yazılan her giriş aynı adlı varsayılanı ezer,
/// listeyi silmez — fiyat değiştiğinde tek satır yeter.
/// </para>
/// </summary>
public sealed class ModelPricingOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Pricing";

    /// <summary>
    /// Önbelleğe yazma çarpanı. Önbellek yazımı girdi fiyatının üzerine bir prim öder;
    /// 5 dakikalık varsayılan ömürde bu 1.25 kattır (1 saatlik ömürde 2 kat).
    /// </summary>
    public decimal CacheWriteMultiplier { get; set; } = 1.25m;

    /// <summary>Önbellekten okuma çarpanı. Okuma girdi fiyatının onda birine gelir.</summary>
    public decimal CacheReadMultiplier { get; set; } = 0.10m;

    /// <summary>
    /// Modeli bilinmeyen görevler için kullanılacak fiyat. Boş bırakılırsa o görevler
    /// hesaba katılmaz ve panelde "fiyatlanamayan" olarak sayılır — bilinmeyen bir modeli
    /// rastgele bir fiyatla toplamak, raporu sessizce yanlış yapardı.
    /// </summary>
    public ModelPrice? Fallback { get; set; }

    /// <summary>
    /// Model adı → fiyat. Anahtar tam ada ya da adın önekine karşılık gelir; tarihli
    /// sürümler (<c>claude-sonnet-4-5-20250929</c>) böylece kendi ailesinin fiyatını bulur.
    /// </summary>
    public Dictionary<string, ModelPrice> Models { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        // Anthropic'in ilk taraf API fiyatları (milyon token başına USD).
        ["claude-fable-5"] = new(10m, 50m),
        ["claude-mythos-5"] = new(10m, 50m),
        ["claude-opus-5"] = new(5m, 25m),
        ["claude-opus-4-8"] = new(5m, 25m),
        ["claude-opus-4-7"] = new(5m, 25m),
        ["claude-opus-4-6"] = new(5m, 25m),
        ["claude-opus-4-5"] = new(5m, 25m),

        // Sonnet 5'in 31 Ağustos 2026'ya kadar süren tanıtım fiyatı 2/10; burada liste
        // fiyatı duruyor, çünkü düşük fiyatı varsaymak raporu olduğundan ucuz gösterirdi.
        ["claude-sonnet-5"] = new(3m, 15m),
        ["claude-sonnet-4-6"] = new(3m, 15m),
        ["claude-sonnet-4-5"] = new(3m, 15m),
        ["claude-haiku-4-5"] = new(1m, 5m),
    };
}

/// <summary>
/// Bir modelin milyon token başına USD fiyatı.
/// </summary>
public sealed class ModelPrice
{
    /// <summary>Yapılandırma bağlayıcısının ihtiyaç duyduğu parametresiz kurucu.</summary>
    public ModelPrice()
    {
    }

    /// <summary>Girdi ve çıktı fiyatıyla yeni bir kayıt oluşturur.</summary>
    /// <param name="inputPerMillion">Girdi fiyatı.</param>
    /// <param name="outputPerMillion">Çıktı fiyatı.</param>
    public ModelPrice(decimal inputPerMillion, decimal outputPerMillion)
    {
        InputPerMillion = inputPerMillion;
        OutputPerMillion = outputPerMillion;
    }

    /// <summary>Girdi token fiyatı.</summary>
    public decimal InputPerMillion { get; set; }

    /// <summary>Çıktı token fiyatı.</summary>
    public decimal OutputPerMillion { get; set; }

    /// <summary>
    /// Önbelleğe yazma fiyatı. Boşsa girdi fiyatı
    /// <see cref="ModelPricingOptions.CacheWriteMultiplier"/> ile çarpılır.
    /// </summary>
    public decimal? CacheWritePerMillion { get; set; }

    /// <summary>
    /// Önbellekten okuma fiyatı. Boşsa girdi fiyatı
    /// <see cref="ModelPricingOptions.CacheReadMultiplier"/> ile çarpılır.
    /// </summary>
    public decimal? CacheReadPerMillion { get; set; }
}
