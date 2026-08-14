namespace AiTaskNotifier.Application.Abstractions.Maintenance;

/// <summary>
/// Veritabanının anlık görüntüsünü alır ve alınmış yedekleri listeler.
/// </summary>
/// <remarks>
/// Yedek almak sağlayıcıya bağlıdır: gömülü dosya veritabanı uygulama içinden
/// kopyalanabilir, ağın öbür ucundaki yönetilen bir sunucu kopyalanamaz.
/// <see cref="IsSupported"/> hangi durumda olduğumuzu söyler; desteklenmeyen kurulumda
/// <see cref="CreateAsync"/> hata verir, sessizce boş yedek üretmez.
/// </remarks>
public interface IDatabaseBackupService
{
    /// <summary>Bu kurulumda uygulama içinden yedek alınabilir mi.</summary>
    bool IsSupported { get; }

    /// <summary>Yedeklerin yazıldığı dizin.</summary>
    string Directory { get; }

    /// <summary>Yeni bir yedek alır ve saklama tavanını aşan eski yedekleri siler.</summary>
    /// <param name="cancellationToken">İptal belirteci.</param>
    /// <returns>Oluşan yedeğin künyesi.</returns>
    Task<BackupFile> CreateAsync(CancellationToken cancellationToken = default);

    /// <summary>Mevcut yedekleri yeniden eskiye doğru listeler.</summary>
    IReadOnlyList<BackupFile> List();

    /// <summary>
    /// Yedek dosyasını okumak için açar. Ad listedeki bir kayıtla birebir eşleşmiyorsa
    /// <see langword="null"/> döner — dizin dışına çıkan bir ad hiçbir koşulda açılmaz.
    /// </summary>
    /// <param name="fileName">Yedek dosyasının adı.</param>
    Stream? OpenRead(string fileName);
}

/// <summary>Alınmış bir yedeğin künyesi.</summary>
/// <param name="FileName">Dosya adı.</param>
/// <param name="SizeBytes">Boyut (bayt).</param>
/// <param name="CreatedAt">Oluşturulma anı (UTC).</param>
public sealed record BackupFile(string FileName, long SizeBytes, DateTimeOffset CreatedAt);
