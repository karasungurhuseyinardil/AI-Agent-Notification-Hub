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
    /// <summary>Adresteki portlardan biri başka bir süreç tarafından dinleniyor mu.</summary>
    /// <param name="urls">Uygulamanın dinleyeceği noktalı virgülle ayrılmış adres(ler).</param>
    public static bool IsPortInUse(string? urls)
    {
        var ports = ParseUris(urls).Select(uri => uri.Port).Distinct().ToHashSet();

        if (ports.Count == 0)
        {
            return false;
        }

        return IPGlobalProperties.GetIPGlobalProperties()
            .GetActiveTcpListeners()
            .Any(listener => ports.Contains(listener.Port));
    }

    /// <summary>
    /// Dinleme adresinden tarayıcı ve yerel yapılandırma için erişilebilir bir URL üretir.
    /// <c>0.0.0.0</c>, <c>+</c>, <c>*</c> veya <c>[::]</c> bağlamaları <c>localhost</c>'a çevrilir.
    /// </summary>
    /// <param name="urls">Dinleme adres(ler)i.</param>
    public static string ResolveBrowserUrl(string? urls)
    {
        var first = ParseUris(urls).FirstOrDefault();
        return first?.GetLeftPart(UriPartial.Authority) ?? "http://localhost:5130";
    }

    /// <summary>Çalışan kopyanın panelini açar; açılamazsa sessizce geçer.</summary>
    /// <param name="url">Panel adresi.</param>
    public static void OpenExisting(string url)
    {
        var target = ResolveBrowserUrl(url);

        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Tarayıcı açılamadı; kullanıcı adresi konsoldan okur.
        }
    }

    private static IEnumerable<Uri> ParseUris(string? urls)
    {
        if (string.IsNullOrWhiteSpace(urls))
        {
            yield break;
        }

        foreach (var raw in urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = raw
                .Replace("://+:", "://localhost:", StringComparison.Ordinal)
                .Replace("://*:", "://localhost:", StringComparison.Ordinal)
                .Replace("://0.0.0.0:", "://localhost:", StringComparison.Ordinal)
                .Replace("://[::]:", "://localhost:", StringComparison.Ordinal);

            if (Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
            {
                yield return uri;
            }
        }
    }
}
