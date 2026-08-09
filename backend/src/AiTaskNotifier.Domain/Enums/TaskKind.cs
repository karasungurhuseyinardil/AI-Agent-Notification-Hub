namespace AiTaskNotifier.Domain.Enums;

/// <summary>
/// Görevin türü. İstatistik ve bildirim ikonu seçimi için kullanılır.
/// </summary>
public enum TaskKind
{
    /// <summary>Sınıflandırılmamış görev.</summary>
    Other = 0,

    /// <summary>Derleme.</summary>
    Build = 1,

    /// <summary>Yeniden düzenleme.</summary>
    Refactor = 2,

    /// <summary>Test çalıştırma.</summary>
    Test = 3,

    /// <summary>Hata giderme.</summary>
    BugFix = 4,

    /// <summary>Kod üretimi.</summary>
    CodeGeneration = 5,

    /// <summary>Veritabanı geçişi.</summary>
    Migration = 6,

    /// <summary>Dağıtım.</summary>
    Deployment = 7,

    /// <summary>Kod incelemesi.</summary>
    Review = 8,

    /// <summary>Araştırma / keşif.</summary>
    Research = 9,
}
