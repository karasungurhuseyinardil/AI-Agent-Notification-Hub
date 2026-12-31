<#
.SYNOPSIS
    Kesinti gözcüsünü Windows oturum açılışında başlatır.

.DESCRIPTION
    Claude Code, yanıt kullanıcı tarafından durdurulduğunda hiçbir hook çalıştırmaz.
    atn-watch.ps1 oturum kayıtlarını izleyip bu boşluğu kapatır; bu script de onu oturum
    açılışında penceresiz başlatan bir Görev Zamanlayıcı görevi kaydeder.

    Backend'i Render'a taşıdıysanız makinede çalışan tek yerel parça budur.

    Kaldırmak için:  Unregister-ScheduledTask -TaskName 'AI Task Notifier Watcher' -Confirm:$false
    Günlük:          ~/.atn/watch.log
#>
param(
    [string]$TaskName = 'AI Task Notifier Watcher',
    [int]$IntervalSeconds = 1,
    [switch]$StartNow
)

$ErrorActionPreference = 'Stop'

$watcher = Join-Path (Split-Path $PSScriptRoot -Parent) 'claude/atn-watch.ps1'

if (-not (Test-Path $watcher)) {
    Write-Error "Gözcü bulunamadı: $watcher"
}

# PowerShell yüklenene kadar pencere boş kalıyor; cmd ne olduğunu hemen yazar.
$action = New-ScheduledTaskAction -Execute 'cmd.exe' `
    -Argument ('/d /c "title AI Task Notifier - Watcher& echo.& echo   AI Task Notifier - Watcher: Claude Code oturumlarını izler. Yükleniyor...& powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "{0}" -IntervalSeconds {1}"' -f $watcher, $IntervalSeconds)

$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME

# Süreç sürekli açık kalmalı; zaman sınırı yok. Dizüstünde pil moduna geçince de durmasın.
# Çökerse yeniden başlasın: gözcü durursa kesintiler sessizce bildirilmez olur.
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero) `
    -RestartInterval (New-TimeSpan -Minutes 1) -RestartCount 3

Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings `
    -Description 'Claude Code kesintilerini yakalar ve açık görevi kapatır.' -Force | Out-Null

Write-Host "Görev kaydedildi: $TaskName"

if ($StartNow) {
    Start-ScheduledTask -TaskName $TaskName
    Write-Host 'Gözcü başlatıldı.'
}
else {
    Write-Host "Şimdi başlatmak için: Start-ScheduledTask -TaskName '$TaskName'"
}
