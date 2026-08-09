namespace AiTaskNotifier.Infrastructure.Persistence;

/// <summary>
/// Veri erişim ayarları. Sağlayıcı seçimi tek anahtarla yapılır ki
/// PostgreSQL'e geçiş kod değişikliği gerektirmesin.
/// </summary>
public sealed class PersistenceOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Persistence";

    /// <summary>Veritabanı sağlayıcısı. Şu an yalnızca <c>Sqlite</c> destekleniyor.</summary>
    public string Provider { get; set; } = "Sqlite";

    /// <summary>Bağlantı dizesi.</summary>
    public string ConnectionString { get; set; } = "Data Source=data/aitasknotifier.db";

    /// <summary>Uygulama açılışında bekleyen migration'lar otomatik uygulansın mı.</summary>
    public bool AutoMigrate { get; set; } = true;

    /// <summary>Ayrıntılı EF Core günlüğü ve hassas veri kaydı (yalnızca geliştirme).</summary>
    public bool EnableDetailedErrors { get; set; }
}
