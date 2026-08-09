namespace AiTaskNotifier.Domain.Enums;

/// <summary>
/// API anahtarının yetki kümesi. Bit maskesi olarak saklanır.
/// </summary>
[Flags]
public enum ApiKeyScope
{
    /// <summary>Yetki yok.</summary>
    None = 0,

    /// <summary>Görev ve istatistik okuma.</summary>
    TaskRead = 1,

    /// <summary>Görev oluşturma, güncelleme, log yazma.</summary>
    TaskWrite = 2,

    /// <summary>Bildirim gönderme ve sağlayıcı testi.</summary>
    NotificationSend = 4,

    /// <summary>Anahtar ve kanal yönetimi dâhil tam yetki.</summary>
    Admin = 8,

    /// <summary>Bir agent'ın ihtiyaç duyduğu tipik yetki bileşimi.</summary>
    Agent = TaskRead | TaskWrite | NotificationSend,
}
