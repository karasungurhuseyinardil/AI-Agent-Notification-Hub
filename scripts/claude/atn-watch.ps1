<#
.SYNOPSIS
    Claude Code oturum kayıtlarını izler ve kullanıcı kesintilerini yakalar.

.DESCRIPTION
    Claude Code, kullanıcı yanıtı durdurduğunda (durdurma düğmesi, Esc, Ctrl+C) hiçbir hook
    çalıştırmaz — `Stop` olayı belgelerinde açıkça "kullanıcı kesintisinde çalışmaz" der.
    Bu yüzden görev sunucuda "çalışıyor" olarak asılı kalır ve telefona hiçbir şey düşmez.

    Kesintinin tek güvenilir izi oturum kaydına düşen şu satırdır:

        {"type":"user","message":{"role":"user","content":[{"type":"text",
         "text":"[Request interrupted by user]"}]}, "sessionId":"...", "cwd":"..."}

    Bir araç çalışırken durdurulduğunda metin "[Request interrupted by user for tool use]"
    olur; o da aynı şekilde yakalanır.

    Bu script oturum kayıtlarını izler, o satırı görür görmez `atn-hook.ps1`'i
    `UserInterrupt` olayıyla çağırır. Görevi kapatma, jeton sayımı, kuyruğa alma gibi işlerin
    tamamı hook'ta zaten var; burada tekrarlanmıyor.

    Yeni dosyalar sondan izlenmeye başlar: açılışta geçmiş kesintiler yeniden bildirilmez.

.PARAMETER ProjectsRoot
    Oturum kayıtlarının kökü. Varsayılan: ~/.claude/projects

.PARAMETER IntervalSeconds
    Yoklama aralığı. Varsayılan 1 saniye — kesintiden bildirime geçen süre budur.

.PARAMETER ReplayExisting
    Var olan dosyaları baştan tarar. Yalnızca sınama için; normal kullanımda kapalı.
#>
[CmdletBinding()]
param(
    [string]$ProjectsRoot = (Join-Path $HOME '.claude/projects'),
    [int]$IntervalSeconds = 1,
    [switch]$ReplayExisting
)

$ErrorActionPreference = 'Stop'

$hookPath = Join-Path $PSScriptRoot 'atn-hook.ps1'
$atnHome = if ($env:ATN_HOME) { $env:ATN_HOME } else { Join-Path $HOME '.atn' }
$logPath = Join-Path $atnHome 'watch.log'

# Kesinti satırının imzaları. Yanıt yazılırken durdurulursa ilki, bir araç çalışırken
# durdurulursa ikincisi yazılır; ikisi de aynı kesintidir.
$interruptMarkers = @('[Request interrupted by user]', '[Request interrupted by user for tool use]')

# Ham metinde ortak önek aranıyor: her satırı JSON'a çevirmek, saniyede bir yoklanan ve
# megabaytlara ulaşabilen kayıt dosyaları için gereksiz pahalı olurdu.
$interruptPrefix = '[Request interrupted by user'

function Write-WatchLog([string]$Message) {
    Write-Host ('  {0:HH:mm}  {1}' -f (Get-Date), $Message)

    try {
        if (-not (Test-Path $atnHome)) {
            New-Item -ItemType Directory -Path $atnHome -Force | Out-Null
        }

        if ((Test-Path $logPath) -and (Get-Item $logPath).Length -gt 65536) {
            $tail = Get-Content $logPath -Tail 100
            Set-Content -Path $logPath -Value $tail -Encoding UTF8
        }

        Add-Content -Path $logPath -Value ('{0} {1}' -f (Get-Date -Format 'o'), $Message) -Encoding UTF8
    }
    catch {
        # Günlük yazılamıyorsa izleme yine sürsün.
    }
}

<#
.SYNOPSIS
    Dosyanın verilen konumundan sonrasını okur ve yeni konumu döner.
.DESCRIPTION
    Claude Code dosyaya yazmaya devam ederken okuyoruz; paylaşımlı kip şart, aksi hâlde
    "başka bir işlem tarafından kullanılıyor" hatası alınır. Yarım kalmış son satır
    okunmaz: bir sonraki turda tamamlanmış hâliyle görülür.
#>
function Read-NewLines {
    param([string]$Path, [long]$Offset)

    $stream = $null
    $reader = $null

    try {
        $stream = [IO.File]::Open($Path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)

        if ($Offset -gt $stream.Length) {
            # Dosya kısalmış (silinip yeniden açılmış): baştan başla.
            $Offset = 0
        }

        $stream.Position = $Offset
        $reader = New-Object IO.StreamReader($stream, [Text.Encoding]::UTF8)

        $text = $reader.ReadToEnd()
        $consumed = $Offset + [Text.Encoding]::UTF8.GetByteCount($text)

        # Son satır yarım kalmış olabilir; tamamlanana kadar bekle.
        $lastBreak = $text.LastIndexOf("`n")

        if ($lastBreak -lt 0) {
            return @{ Lines = @(); Offset = $Offset }
        }

        $complete = $text.Substring(0, $lastBreak + 1)
        $consumed = $Offset + [Text.Encoding]::UTF8.GetByteCount($complete)

        return @{
            Lines  = $complete -split "`r?`n" | Where-Object { $_ }
            Offset = $consumed
        }
    }
    catch [IO.IOException] {
        # Dosya o an kilitli; sonraki turda yeniden denenir.
        return @{ Lines = @(); Offset = $Offset }
    }
    finally {
        if ($reader) { $reader.Dispose() }
        elseif ($stream) { $stream.Dispose() }
    }
}

<#
.SYNOPSIS
    Kesinti satırından oturum kimliğini ve çalışma dizinini çıkarır.
.DESCRIPTION
    Yalnızca imzayı içeren satırlar JSON'a çevrilir. Satırın gerçekten kesinti kaydı olduğu
    doğrulanır: aynı metin bir araç sonucunun ya da bir istemin içinde de geçebilir, o
    satırlar görevi kapatmamalı.
#>
function Get-InterruptInfo([string]$Line) {
    try {
        $entry = $Line | ConvertFrom-Json
    }
    catch {
        return $null
    }

    if ($entry.type -ne 'user' -or -not $entry.sessionId) { return $null }

    $content = $entry.message.content
    if ($content -isnot [Array]) { return $null }

    # Kesinti kaydı tek parçadan oluşur ve o parça tam olarak imzadır.
    foreach ($part in $content) {
        if ($part.type -eq 'text' -and $interruptMarkers -ccontains ([string]$part.text).Trim()) {
            return @{
                SessionId = [string]$entry.sessionId
                Cwd       = [string]$entry.cwd
            }
        }
    }

    return $null
}

function Invoke-InterruptHook {
    param([string]$SessionId, [string]$Cwd, [string]$TranscriptPath)

    $payload = @{
        hook_event_name = 'UserInterrupt'
        session_id      = $SessionId
        transcript_path = $TranscriptPath
        cwd             = $Cwd
    } | ConvertTo-Json -Compress

    try {
        # Gövde argüman olarak değil stdin üzerinden veriliyor: hook zaten böyle çağrılıyor
        # ve argüman yolunda Türkçe karakterler kod sayfasına takılıyor.
        $payload | & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $hookPath | Out-Null
        Write-WatchLog "kesinti bildirildi: $SessionId"
    }
    catch {
        Write-WatchLog "kesinti bildirilemedi: $SessionId — $($_.Exception.Message)"
    }
}

if (-not (Test-Path $hookPath)) {
    throw "Hook bulunamadı: $hookPath"
}

# Windows Terminal "-WindowStyle Hidden" ayarını yok sayabiliyor; pencere görünürse ne olduğu belli olsun.
try { $Host.UI.RawUI.WindowTitle = 'AI Task Notifier - Watcher' } catch { }
Write-Host "`n  AI TASK NOTIFIER - WATCHER" -ForegroundColor Green
Write-Host '  Claude Code oturumlarını izler. Yanıtı durdurduğunda görevi kapatır ve bildirim gönderir.'
Write-Host '  Bu pencere açık kaldığı sürece çalışır. Küçültebilirsin, kapatma.' -ForegroundColor Yellow
Write-Host "  Kayıt: $logPath`n" -ForegroundColor DarkGray

Write-WatchLog "izleme basladi: $ProjectsRoot (aralik ${IntervalSeconds}sn)"

# Dosya yolu -> okunmuş bayt sayısı. Süreç ömrü boyunca bellekte; kalıcı olması gerekmiyor,
# çünkü yeniden başlarken zaten sondan devam etmek istiyoruz.
$offsets = @{}

while ($true) {
    try {
        if (Test-Path $ProjectsRoot) {
            $files = Get-ChildItem -Path $ProjectsRoot -Filter '*.jsonl' -File -Recurse -ErrorAction SilentlyContinue

            foreach ($file in $files) {
                $known = $offsets.ContainsKey($file.FullName)

                if (-not $known) {
                    # İlk görüş: sondan başla ki açılışta geçmiş kesintiler yeniden bildirilmesin.
                    $offsets[$file.FullName] = if ($ReplayExisting) { 0L } else { $file.Length }
                    if (-not $ReplayExisting) { continue }
                }

                if ($file.Length -eq $offsets[$file.FullName]) { continue }

                $result = Read-NewLines -Path $file.FullName -Offset $offsets[$file.FullName]
                $offsets[$file.FullName] = $result.Offset

                foreach ($line in $result.Lines) {
                    if ($line.IndexOf($interruptPrefix, [StringComparison]::Ordinal) -lt 0) { continue }

                    $info = Get-InterruptInfo $line
                    if (-not $info) { continue }

                    Invoke-InterruptHook -SessionId $info.SessionId -Cwd $info.Cwd -TranscriptPath $file.FullName
                }
            }
        }
    }
    catch {
        # Tek bir tur patlarsa izleme durmasın; ~/.claude altında dosyalar sürekli
        # oluşup siliniyor ve geçici hatalar beklenen bir durum.
        Write-WatchLog "tur hatasi: $($_.Exception.Message)"
    }

    Start-Sleep -Seconds $IntervalSeconds
}
