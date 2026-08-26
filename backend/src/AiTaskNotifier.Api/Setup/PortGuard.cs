using System.Diagnostics;
using System.Net.NetworkInformation;

namespace AiTaskNotifier.Api.Setup;

/// <summary>
/// Aynı portu dinleyen ikinci bir kopyanın açılmasını engeller.
/// </summary>
/// <remarks>
/// Taşınabilir exe'ye çift tıklayan kullanıcı, arka planda zaten bir ATN çalıştığını
/// bilmiyor olabilir (oturum açılışı görevi sessizce başlatıyor). O durumda uygulama
/// "address already in use" ile ölür ve pencere kapanır: kullanıcı hiçbir şey anlamaz.
/// Bunun yerine çalışan kopyanın paneli açılır ve süreç sakince sonlanır.
/// <para>
/// Kontrol veritabanına dokunmadan önce yapılmalı: aynı SQLite dosyasına ikinci bir
/// migration turu açmak dosyayı kilitli bulur.
/// </para>
/// </remarks>
public static class PortGuard
{
    /// <summary>Adresteki port başka bir süreç tarafından dinleniyor mu.</summary>
    /// <param name="url">Uygulamanın dinleyeceği adres.</param>
    public static bool IsPortInUse(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        return IPGlobalProperties.GetIPGlobalProperties()
            .GetActiveTcpListeners()
            .Any(listener => listener.Port == uri.Port);
    }

    /// <summary>Çalışan kopyanın panelini açar; açılamazsa sessizce geçer.</summary>
    /// <param name="url">Panel adresi.</param>
    public static void OpenExisting(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Tarayıcı açılamadı; kullanıcı adresi konsoldan okur.
        }
    }
}
