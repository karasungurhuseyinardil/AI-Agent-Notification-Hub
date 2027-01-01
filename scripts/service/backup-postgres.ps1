<#
.SYNOPSIS
    Buluttaki PostgreSQL veritabanının yedeğini bu bilgisayara alır.

.DESCRIPTION
    Uygulama yalnızca SQLite'ı yedekler ve Supabase'in ücretsiz planında yedek yoktur; bu
    script o boşluğu kapatır. Yedek pg_dump ile alınır, pg_restore ile okunabildiği
    doğrulanır ve ancak ondan sonra klasöre girer. En yeni 14 yedek saklanır.

    Bağlantı dizesi ~/.atn/secrets/postgres.txt dosyasından okunur; sunucuya verdiğiniz
    değerin aynısı ("Host=...;Username=...") ya da postgresql:// adresi olabilir. Parola
    komut satırına ve günlüğe yazılmaz.

    Yedek alınamazsa telefona bildirim gider.

    -Install      her gün çalışan bir Görev Zamanlayıcı görevi kaydeder
    Kaldırmak:    Unregister-ScheduledTask -TaskName 'AI Task Notifier Yedek' -Confirm:$false
    Geri yükleme: pg_restore --no-owner --no-privileges -d <bos-veritabani> <dosya>
                  ("public şeması zaten var" uyarısı zararsızdır)
    Günlük:       ~/.atn/backup.log
#>
param(
    [string]$ConnectionFile = (Join-Path $HOME '.atn/secrets/postgres.txt'),
    [string]$Directory = (Join-Path $HOME '.atn/backups/postgres'),
    [int]$RetainCount = 14,
    [string]$At = '13:00',
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
$TaskName = 'AI Task Notifier Yedek'
$LogPath = Join-Path $HOME '.atn/backup.log'

function Write-BackupLog([string]$Message) {
    Add-Content -Path $LogPath -Value ('{0} {1}' -f (Get-Date -Format 'o'), $Message) -Encoding UTF8
    Write-Host $Message
}

# pg_dump bağlantıyı PG* ortam değişkenlerinden okur; parola süreç listesinde görünmez.
function Get-PostgresEnvironment([string]$Text) {
    if ($Text -match '^postgres(ql)?://') {
        $uri = [Uri]$Text
        $user, $password = $uri.UserInfo -split ':', 2
        $values = @{
            host     = $uri.Host
            port     = $(if ($uri.Port -gt 0) { $uri.Port } else { 5432 })
            database = $uri.AbsolutePath.TrimStart('/')
            username = [Uri]::UnescapeDataString($user)
            password = [Uri]::UnescapeDataString($password)
        }
    }
    else {
        $builder = New-Object System.Data.Common.DbConnectionStringBuilder
        $builder.set_ConnectionString($Text)
        $values = @{ port = 5432 }
        foreach ($key in @($builder.Keys)) {
            switch -Regex ($key) {
                '^(host|server)$' { $values.host = $builder[$key] }
                '^port$' { $values.port = $builder[$key] }
                '^(database|db)$' { $values.database = $builder[$key] }
                '^(username|user id|user|userid)$' { $values.username = $builder[$key] }
                '^(password|pwd)$' { $values.password = $builder[$key] }
            }
        }
    }

    foreach ($name in 'host', 'database', 'username', 'password') {
        if (-not $values[$name]) { throw "Bağlantı dizesinde '$name' yok: $ConnectionFile" }
    }

    # Dize şifreli bağlantı istiyorsa düz bağlantıya düşülmesin.
    $sslMode = if ($Text -match '(?i)ssl\s*mode\s*=\s*(require|verify)') { 'require' } else { 'prefer' }

    return @{
        PGSSLMODE         = $sslMode
        PGHOST            = $values.host
        PGPORT            = [string]$values.port
        PGDATABASE        = $values.database
        PGUSER            = $values.username
        PGPASSWORD        = $values.password
        PGCONNECT_TIMEOUT = '30'
    }
}

function Find-PostgresTool([string]$Name) {
    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    # En yeni sürüm: pg_dump kendisinden yeni sunucuyu yedekleyemez.
    $found = Get-ChildItem "$env:ProgramFiles\PostgreSQL\*\bin\$Name.exe" -ErrorAction SilentlyContinue |
        Sort-Object { [double]($_.Directory.Parent.Name) } | Select-Object -Last 1
    if ($found) { return $found.FullName }

    throw "$Name bulunamadı. PostgreSQL istemci araçlarını kurun."
}

# 5.1, hata çıktısı yazan programı $ErrorActionPreference='Stop' altında istisnaya çeviriyor;
# sonuca çıkış kodundan bakılır.
function Invoke-PostgresTool([string]$Name, [string[]]$Arguments) {
    $tool = Find-PostgresTool $Name
    $ErrorActionPreference = 'Continue'
    $output = & $tool @Arguments 2>&1 | ForEach-Object { [string]$_ }
    if ($LASTEXITCODE -ne 0) { throw "$Name hata verdi: $(($output | Select-Object -Last 3) -join ' ')" }
    return $output
}

if ($Install) {
    $action = New-ScheduledTaskAction -Execute 'powershell.exe' `
        -Argument ('-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "{0}"' -f $PSCommandPath)
    $trigger = New-ScheduledTaskTrigger -Daily -At $At

    # Bilgisayar o saatte kapalıysa açılınca çalışır.
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
        -StartWhenAvailable -RunOnlyIfNetworkAvailable -ExecutionTimeLimit (New-TimeSpan -Hours 1) `
        -RestartInterval (New-TimeSpan -Minutes 30) -RestartCount 3

    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings `
        -Description 'Buluttaki veritabanının günlük yedeğini alır.' -Force | Out-Null
    Write-Host "Görev kaydedildi: $TaskName (her gün $At)"
    exit 0
}

$saved = @{}
$partial = $null

try {
    if (-not (Test-Path $ConnectionFile)) { throw "Bağlantı dosyası yok: $ConnectionFile" }

    $environment = Get-PostgresEnvironment ([IO.File]::ReadAllText($ConnectionFile).Trim([char]0xFEFF, ' ', "`r", "`n", '"'))
    foreach ($name in $environment.Keys) {
        $saved[$name] = [Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name, $environment[$name])
    }

    New-Item -ItemType Directory -Path $Directory -Force | Out-Null
    $target = Join-Path $Directory ('atn-{0}.dump' -f (Get-Date -Format 'yyyyMMdd-HHmmss'))
    $partial = "$target.tmp"

    # Yalnızca uygulamanın şeması: Supabase'in kendi şemaları başka sunucuya yüklenemez.
    Invoke-PostgresTool 'pg_dump' @('--format=custom', '--no-owner', '--no-privileges', '--schema=public', "--file=$partial") | Out-Null

    $tables = @(Invoke-PostgresTool 'pg_restore' @('--list', $partial) | Where-Object { $_ -match ' TABLE DATA ' }).Count
    if ($tables -eq 0) { throw 'Yedekte tablo yok.' }

    Move-Item $partial $target
    Get-ChildItem $Directory -Filter 'atn-*.dump' | Sort-Object Name -Descending |
        Select-Object -Skip $RetainCount | Remove-Item -Force

    Write-BackupLog ('yedek alındı: {0} ({1:N0} KB, {2} tablo)' -f (Split-Path $target -Leaf), ((Get-Item $target).Length / 1KB), $tables)
}
catch {
    Write-BackupLog "yedek alınamadı: $($_.Exception.Message)"
    if ($partial -and (Test-Path $partial)) { Remove-Item $partial -Force }

    # Sessizce duran yedek aylarca fark edilmeyebilir.
    try { & (Join-Path (Split-Path $PSScriptRoot -Parent) 'atn.ps1') notify 'Veritabanı yedeği alınamadı' 'Ayrıntı: ~/.atn/backup.log' | Out-Null } catch { }
    exit 1
}
finally {
    foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
}
