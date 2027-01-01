namespace AiTaskNotifier.Infrastructure.Notifications.Fcm;

/// <summary>
/// Firebase Cloud Messaging ayarları (<c>Notifications:Fcm</c>). Boş bırakılırsa mobil
/// uygulama yine çalışır, yalnızca anlık bildirim düşmez.
/// </summary>
public sealed class FcmOptions
{
    /// <summary>Yapılandırma bölümünün adı.</summary>
    public const string SectionName = "Notifications:Fcm";

    /// <summary>Firebase servis hesabı JSON'unun kendisi (ham ya da base64). Gizlidir.</summary>
    public string? ServiceAccountJson { get; set; }

    /// <summary>Servis hesabı dosyasının yolu; <see cref="ServiceAccountJson"/> boşken okunur.</summary>
    public string? ServiceAccountPath { get; set; }

    /// <summary>
    /// Mobil uygulamanın Firebase'e bağlanırken kullandığı istemci ayarları. Gizli değildir:
    /// Firebase bunları her uygulamanın içinde zaten açık dağıtır.
    /// </summary>
    public FcmClientOptions Client { get; set; } = new();
}

/// <summary>Firebase istemci tanımlayıcıları (<c>google-services.json</c> içindeki değerler).</summary>
public sealed class FcmClientOptions
{
    /// <summary>Android uygulama kimliği (<c>mobilesdk_app_id</c>).</summary>
    public string? AppId { get; set; }

    /// <summary>İstemci API anahtarı (<c>current_key</c>).</summary>
    public string? ApiKey { get; set; }

    /// <summary>Gönderen kimliği (<c>project_number</c>).</summary>
    public string? SenderId { get; set; }
}
