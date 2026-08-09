namespace AiTaskNotifier.Domain.Enums;

/// <summary>
/// Göreve iliştirilen log satırının önem seviyesi.
/// <c>Microsoft.Extensions.Logging.LogLevel</c> ile karışmaması için ayrı adlandırıldı.
/// </summary>
public enum TaskLogLevel
{
    /// <summary>Ayrıntılı izleme.</summary>
    Trace = 0,

    /// <summary>Hata ayıklama bilgisi.</summary>
    Debug = 1,

    /// <summary>Genel akış bilgisi.</summary>
    Information = 2,

    /// <summary>Dikkat gerektiren ama akışı durdurmayan durum.</summary>
    Warning = 3,

    /// <summary>Hata.</summary>
    Error = 4,

    /// <summary>Görevi sonlandıran kritik hata.</summary>
    Critical = 5,
}
