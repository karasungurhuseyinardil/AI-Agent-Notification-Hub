namespace AiTaskNotifier.Domain.Enums;

/// <summary>
/// Panel kullanıcısının rolü. Rol yalnızca kullanıcı yönetimine erişimi belirler;
/// görev, anahtar ve bildirim verisi her iki rolde de yalnızca kendi sahibine görünür.
/// </summary>
public enum UserRole
{
    /// <summary>Yalnızca kendi verisini görür ve yönetir.</summary>
    Member = 0,

    /// <summary>Kullanıcı açıp kapatabilir. Başkasının görevlerini yine göremez.</summary>
    Admin = 1,
}
