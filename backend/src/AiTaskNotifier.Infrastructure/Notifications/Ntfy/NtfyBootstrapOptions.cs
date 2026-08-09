namespace AiTaskNotifier.Infrastructure.Notifications.Ntfy;

/// <summary>
/// İlk açılışta oluşturulacak varsayılan ntfy kanalının ayarları.
/// Sıfırdan kurulumda kullanıcıyı el ile kanal tanımlamaya zorlamamak için vardır.
/// </summary>
public sealed class NtfyBootstrapOptions
{
    /// <summary>Yapılandırma bölümü adı.</summary>
    public const string SectionName = "Notifications:Ntfy";

    /// <summary>Varsayılan kanal oluşturulsun mu.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>ntfy sunucusu.</summary>
    public string Server { get; set; } = NtfySettings.DefaultServer;

    /// <summary>
    /// Yayın konusu. Boş bırakılırsa tahmin edilmesi zor bir konu üretilir ve günlüğe yazılır.
    /// Konu adı bir sırdır: bilen herkes bildirimlerinizi okuyabilir.
    /// </summary>
    public string? Topic { get; set; }

    /// <summary>Erişim jetonu (korumalı sunucular için).</summary>
    public string? Token { get; set; }
}
