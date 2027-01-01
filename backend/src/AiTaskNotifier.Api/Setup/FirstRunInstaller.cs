using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using AiTaskNotifier.Application.Common;
using AiTaskNotifier.Infrastructure.Persistence;

namespace AiTaskNotifier.Api.Setup;

/// <summary>
/// Taşınabilir sürümün ilk çalıştırmasında kurulumu tamamlar: hook'ları bağlar, oturum
/// açılışı görevlerini kaydeder, paneli açar.
/// </summary>
/// <remarks>
/// <para>
/// Amaç, exe'yi çift tıklayan kullanıcının başka hiçbir şey yapmak zorunda kalmaması.
/// Adımlar tek tek en iyi çaba ile yürütülür ve hiçbiri uygulamayı düşürmez: kurulum yarıda
/// kalsa bile bildirim altyapısının kendisi çalışır durumdadır.
/// </para>
/// <para>
/// Yalnızca taşınabilir kipte ve Windows'ta çalışır. Bir kez tamamlandığında exe'nin yanına
/// <c>atn.installed</c> işaret dosyası bırakır; sonraki açılışlar kuruluma hiç girmez.
/// Girseydi her başlatmada zamanlanmış görev yeniden kaydedilir ve kullanıcının elle yaptığı
/// değişiklik ezilirdi.
/// </para>
/// </remarks>
public sealed class FirstRunInstaller
{
    /// <summary>Kurulumun tamamlandığını gösteren işaret dosyası.</summary>
    public const string MarkerFileName = "atn.installed";

    /// <summary>Oturum açılışında backend'i başlatan görevin adı.</summary>
    private const string BackendTaskName = "AI Task Notifier";

    /// <summary>Kesinti gözcüsünü başlatan görevin adı.</summary>
    private const string WatcherTaskName = "AI Task Notifier Watcher";

    private readonly ILogger<FirstRunInstaller> _logger;
    private readonly List<string> _summary = [];
    private bool _hasCriticalFailure;

    /// <summary>Yeni bir <see cref="FirstRunInstaller"/> oluşturur.</summary>
    /// <param name="logger">Günlükçü.</param>
    public FirstRunInstaller(ILogger<FirstRunInstaller> logger) => _logger = logger;

    /// <summary>Kurulumun bu makinede çalıştırılıp çalıştırılmayacağını söyler.</summary>
    /// <param name="isPortable">Taşınabilir kipte mi.</param>
    public static bool ShouldRun(bool isPortable)
    {
        if (!isPortable || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        // Kaçış kapısı: USB'den geçici çalıştıran kullanıcı bunu verip yalnızca servisi açar.
        if (Environment.GetEnvironmentVariable("ATN_SKIP_SETUP") == "1")
        {
            return false;
        }

        return !File.Exists(Path.Combine(AppContext.BaseDirectory, MarkerFileName));
    }

    /// <summary>Kurulumu yürütür. Hiçbir adım istisna fırlatmaz.</summary>
    /// <param name="panelUrl">Panelin adresi.</param>
    /// <param name="initialization">İlk çalıştırmada üretilen değerler.</param>
    public void Run(string panelUrl, DatabaseInitializationResult initialization)
    {
        ArgumentNullException.ThrowIfNull(initialization);

        _logger.LogInformation("İlk kurulum başlıyor…");

        var baseDirectory = AppContext.BaseDirectory;
        var exePath = Path.Combine(baseDirectory, "AiTaskNotifier.exe");
        var hookPath = Path.Combine(baseDirectory, "agent-scripts", "claude", "atn-hook.ps1");
        var watcherPath = Path.Combine(baseDirectory, "agent-scripts", "claude", "atn-watch.ps1");

        WriteAtnConfig(panelUrl, initialization.ApiKey);
        InstallClaudeHooks(hookPath);
        RegisterLogonTask(BackendTaskName, exePath, arguments: null);

        if (File.Exists(watcherPath))
        {
            RegisterLogonTask(
                WatcherTaskName,
                "powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{watcherPath}\"");
        }
        else
        {
            Step($"Görev Zamanlayıcı: {WatcherTaskName}", "atlandı — agent-scripts klasörü yok");
        }

        OpenPanel(panelUrl);
        WriteSummary(panelUrl, initialization);

        // İşaret dosyası yalnızca kurulum kritik hata almadıysa yazılır; aksi hâlde
        // bir sonraki açılış adımları yeniden dener.
        if (!_hasCriticalFailure)
        {
            try
            {
                Touch(Path.Combine(baseDirectory, MarkerFileName));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(exception, "Kurulum işaret dosyası yazılamadı.");
            }
        }

        _logger.LogInformation("İlk kurulum tamamlandı.");
    }

    /// <summary>
    /// Hook'ların ve <c>atn</c> CLI'ının okuduğu <c>~/.atn/config</c> dosyasını yazar.
    /// </summary>
    /// <remarks>
    /// Var olan dosyaya dokunulmaz: kullanıcı zaten bir sunucuya (ör. Render) bağlıysa,
    /// taşınabilir sürümü bir kez açmak onun yapılandırmasını localhost'a çevirmemeli.
    /// </remarks>
    private void WriteAtnConfig(string panelUrl, string? apiKey)
    {
        var configPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".atn",
            "config");

        if (apiKey is null)
        {
            // Anahtar yalnızca üretildiği anda ham hâlde görülebiliyor; veritabanı zaten
            // varsa geri okunamaz. Dosya da yoksa kullanıcı sessizce anahtarsız kalırdı.
            Step(
                "~/.atn/config",
                File.Exists(configPath)
                    ? "korundu — dosya zaten vardı"
                    : "yazılamadı — anahtar bu açılışta üretilmedi; panelden 'API Anahtarları' "
                      + "ekranından yeni bir anahtar üretip dosyaya KEY= satırı olarak yazın");

            return;
        }

        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".atn");

            Directory.CreateDirectory(directory);

            if (File.Exists(configPath))
            {
                Step("~/.atn/config", "korundu — dosya zaten vardı");
                return;
            }

            File.WriteAllLines(configPath, [$"URL={panelUrl}", $"KEY={apiKey}"], new UTF8Encoding(false));
            Step("~/.atn/config", "yazıldı");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Fail("~/.atn/config", exception);
        }
    }

    /// <summary>Claude Code ayar dosyasına hook'ları ekler; mevcut yapılandırma korunur.</summary>
    private void InstallClaudeHooks(string hookPath)
    {
        try
        {
            if (!File.Exists(hookPath))
            {
                Step("Claude hook'ları", "atlandı — agent-scripts klasörü yok");
                return;
            }

            var claudeDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".claude");

            if (!Directory.Exists(claudeDirectory))
            {
                Step("Claude hook'ları", "atlandı — Claude Code kurulu değil");
                return;
            }

            var settingsPath = Path.Combine(claudeDirectory, "settings.json");
            var existing = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;

            var command = $"powershell -NoProfile -ExecutionPolicy Bypass -File \"{hookPath}\"";
            var (json, changed) = ClaudeSettingsMerger.AddHooks(existing, command);

            if (!changed)
            {
                Step("Claude hook'ları", "zaten kuruluydu");
                return;
            }

            // Yedek, değiştirmeden önce: kullanıcının yapılandırması bizim hatamızla kaybolmamalı.
            if (existing is not null)
            {
                File.WriteAllText(settingsPath + ".atn-yedek", existing, new UTF8Encoding(false));
            }

            File.WriteAllText(settingsPath, json, new UTF8Encoding(false));
            Step("Claude hook'ları", $"kuruldu ({string.Join(", ", ClaudeSettingsMerger.Events)})");
        }
        catch (Exception exception)
        {
            _hasCriticalFailure = true;
            Fail("Claude hook'ları", exception);
        }
    }

    /// <summary>Oturum açılışında çalışacak zamanlanmış görevi kaydeder.</summary>
    /// <remarks>
    /// <c>schtasks.exe</c> kullanılmıyor: AzureAD ile oturum açılan makinelerde yükseltilmemiş
    /// süreçten çağrıldığında görev adı yepyeni olsa bile "Erişim engellendi" veriyor.
    /// PowerShell'in <c>Register-ScheduledTask</c> cmdlet'i aynı hakla sorunsuz kaydediyor;
    /// depodaki kurulum script'leri de bunu kullanıyor.
    /// </remarks>
    private void RegisterLogonTask(string taskName, string program, string? arguments)
    {
        try
        {
            // Var olan görev ezilmiyor: kullanıcı kendi eliyle ayarlamış olabilir ve kurulum
            // her açılışta üzerine yazsaydı o ayar sessizce kaybolurdu.
            if (TaskExists(taskName))
            {
                Step($"Görev Zamanlayıcı: {taskName}", "zaten kayıtlı, dokunulmadı");
                return;
            }

            var argument = arguments is null
                ? string.Empty
                : $" -Argument '{Escape(arguments)}'";

            var script =
                $"$a = New-ScheduledTaskAction -Execute '{Escape(program)}'{argument}; " +
                "$t = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME; " +
                "$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries " +
                "-StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero); " +
                $"Register-ScheduledTask -TaskName '{Escape(taskName)}' -Action $a -Trigger $t -Settings $s -Force | Out-Null";

            var (exitCode, error) = RunProcess(
                "powershell.exe",
                ["-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", script]);

            Step(
                $"Görev Zamanlayıcı: {taskName}",
                exitCode == 0 ? "kaydedildi" : $"başarısız (çıkış {exitCode}) — {Summarize(error)}");
        }
        catch (Exception exception)
        {
            Fail($"Görev Zamanlayıcı: {taskName}", exception);
        }
    }

    /// <summary>Aynı adlı bir görev zaten kayıtlı mı.</summary>
    private static bool TaskExists(string taskName)
    {
        var (exitCode, _) = RunProcess(
            "powershell.exe",
            [
                "-NoProfile",
                "-Command",
                $"if (Get-ScheduledTask -TaskName '{Escape(taskName)}' -ErrorAction SilentlyContinue) {{ exit 0 }} else {{ exit 1 }}",
            ]);

        return exitCode == 0;
    }

    /// <summary>PowerShell tek tırnaklı dizesine gömmek için tırnakları ikiler.</summary>
    private static string Escape(string value) => value.Replace("'", "''", StringComparison.Ordinal);

    /// <summary>Hata çıktısını tek satıra indirip kısaltır; özet dosyası okunabilir kalsın.</summary>
    private static string Summarize(string error)
    {
        var single = error.ReplaceLineEndings(" ").Trim();

        if (single.Length == 0)
        {
            return "çıktı yok";
        }

        return single.Length <= 200 ? single : single[..200];
    }

    /// <summary>Paneli varsayılan tarayıcıda açar.</summary>
    private void OpenPanel(string panelUrl)
    {
        try
        {
            Process.Start(new ProcessStartInfo(panelUrl) { UseShellExecute = true })?.Dispose();
            Step("Panel", "tarayıcıda açıldı");
        }
        catch (Exception exception)
        {
            Fail("Panel", exception);
        }
    }

    /// <summary>Kurulum özetini ilk çalıştırma dosyasının sonuna ekler.</summary>
    private void WriteSummary(string panelUrl, DatabaseInitializationResult initialization)
    {
        var lines = new List<string> { string.Empty, "KURULUM ÖZETİ" };

        lines.AddRange(_summary.Select(item => "  " + item));
        lines.Add(string.Empty);
        lines.Add($"  Panel: {panelUrl}");

        if (initialization.NtfyTopicUrl is not null)
        {
            lines.Add($"  Telefonda ntfy uygulamasıyla bu konuya abone olun: {initialization.NtfyTopicUrl}");
        }

        lines.Add(string.Empty);
        lines.Add("  Kaldırmak için: bu klasörü silin, Görev Zamanlayıcı'dan");
        lines.Add($"  '{BackendTaskName}' ve '{WatcherTaskName}' görevlerini kaldırın.");

        try
        {
            File.AppendAllLines(
                Path.Combine(AppContext.BaseDirectory, "ILK-CALISTIRMA.txt"),
                lines,
                new UTF8Encoding(true));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Kurulum özeti dosyaya yazılamadı.");
        }

        foreach (var item in _summary)
        {
            _logger.LogInformation("Kurulum — {Step}", item);
        }
    }

    private static (int ExitCode, string Error) RunProcess(string fileName, string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo);

        if (process is null)
        {
            return (-1, "süreç başlatılamadı");
        }

        // Stdout ve stderr eşzamanlı okunur: sırayla ReadToEnd çağırmak çıktı tamponu
        // dolduğunda kilitlenmeye yol açar ve 30 saniyelik zaman aşımı hiç devreye girmez.
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        try
        {
            var outputTask = process.StandardOutput.ReadToEndAsync(cts.Token);
            var errorTask = process.StandardError.ReadToEndAsync(cts.Token);
            var exitTask = process.WaitForExitAsync(cts.Token);

            Task.WhenAll(outputTask, errorTask, exitTask).GetAwaiter().GetResult();

            var error = errorTask.Result;
            var output = outputTask.Result;

            // schtasks/powershell hatayı bazen standart çıktıya yazıyor; ikisi de boşsa çağıran bunu söyler.
            return (process.ExitCode, string.IsNullOrWhiteSpace(error) ? output : error);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Süreç zaten sonlanmış olabilir.
            }

            return (-1, "süreç zaman aşımına uğradı");
        }
    }

    private static void Touch(string path) => File.WriteAllText(path, string.Empty);

    private void Step(string name, string result) => _summary.Add($"{name}: {result}");

    private void Fail(string name, Exception exception)
    {
        _logger.LogWarning(exception, "Kurulum adımı başarısız: {Step}", name);
        _summary.Add($"{name}: başarısız — {exception.Message}");
    }
}
