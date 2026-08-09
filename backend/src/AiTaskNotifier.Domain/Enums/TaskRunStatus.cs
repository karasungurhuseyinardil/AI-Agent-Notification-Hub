namespace AiTaskNotifier.Domain.Enums;

/// <summary>
/// Bir görevin yaşam döngüsündeki durumu. Sayısal değerler kalıcıdır; değiştirilmemelidir.
/// </summary>
public enum TaskRunStatus
{
    /// <summary>Kayıt oluştu, henüz çalışmaya başlamadı.</summary>
    Pending = 0,

    /// <summary>Görev aktif olarak çalışıyor.</summary>
    Running = 1,

    /// <summary>Görev dış bir girdiyi (kullanıcı onayı, kilit, kaynak) bekliyor.</summary>
    Waiting = 2,

    /// <summary>Derleme adımı çalışıyor.</summary>
    BuildRunning = 3,

    /// <summary>Test adımı çalışıyor.</summary>
    TestsRunning = 4,

    /// <summary>Görev başarıyla tamamlandı. Terminal durum.</summary>
    Succeeded = 100,

    /// <summary>Görev hata ile sonlandı. Terminal durum.</summary>
    Failed = 101,

    /// <summary>Görev kullanıcı tarafından iptal edildi. Terminal durum.</summary>
    Cancelled = 102,

    /// <summary>Görev sinyal göndermeyi kestiği için zaman aşımına uğradı. Terminal durum.</summary>
    TimedOut = 103,
}
