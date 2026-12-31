<#
.SYNOPSIS
    Backend'i Windows oturum açılışında otomatik başlatır.

.DESCRIPTION
    İki iş yapar:
      1. Backend'i Release olarak ~/.atn/service altına yayımlar. Ayrı klasör olması
         önemlidir: geliştirirken `dotnet build` çalıştırdığınızda çalışan süreç bin/Debug
         altındaki dosyaları kilitlemesin.
      2. Oturum açılışında run-backend.ps1'i çağıran bir Görev Zamanlayıcı görevi kaydeder.

    Veritabanı paylaşılır: yayımlanmış sürüm de geliştirme sırasında kullandığınız SQLite
    dosyasını açar, yoksa API anahtarınız ve ntfy kanalınız orada olmaz.

    Kaldırmak için:  Unregister-ScheduledTask -TaskName 'AI Task Notifier Backend' -Confirm:$false
    Güncellemek için: bu script'i yeniden çalıştırın (yayım tazelenir).
#>
param(
    [string]$TaskName = 'AI Task Notifier Backend',
    [string]$PublishDir = (Join-Path $HOME '.atn/service'),
    [int]$Port = 5130,
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project = Join-Path $repo 'backend/src/AiTaskNotifier.Api'
$runner = Join-Path $PSScriptRoot 'run-backend.ps1'

if (-not $SkipPublish) {
    Write-Host "Yayımlanıyor -> $PublishDir"
    dotnet publish $project -c Release -o $PublishDir | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Error 'dotnet publish başarısız.' }
}

# PowerShell yüklenene kadar pencere boş kalıyor; cmd ne olduğunu hemen yazar.
$action = New-ScheduledTaskAction -Execute 'cmd.exe' `
    -Argument ('/d /c "title AI Task Notifier - Backend& echo.& echo   AI Task Notifier - Backend: bildirim sunucusunu başlatır. Yükleniyor...& powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "{0}" -PublishDir "{1}" -Port {2}"' -f $runner, $PublishDir, $Port)

$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME

# Dizüstünde pil modunda da çalışsın; backend saniyeler süren bir iş değil, sürekli açık kalmalı.
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero)

Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings `
    -Description 'AI Task Notifier backend — oturum açılışında arka planda başlar.' -Force | Out-Null

Write-Host "Görev kaydedildi: $TaskName"
Write-Host "Şimdi başlatmak için: Start-ScheduledTask -TaskName '$TaskName'"
