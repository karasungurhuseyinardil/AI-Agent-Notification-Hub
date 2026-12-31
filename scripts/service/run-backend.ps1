<#
.SYNOPSIS
    Yayımlanmış backend'i arka planda, penceresiz başlatır.

.DESCRIPTION
    Oturum açılışında Görev Zamanlayıcı bu script'i çağırır. Zaten 5130'u dinleyen bir
    süreç varsa (örneğin `dotnet run` ile elle açtıysanız) hiçbir şey yapmaz — iki backend
    aynı SQLite dosyasına yazmasın.

    Veritabanı yolu mutlak verilir: yayımlanmış çıktı başka klasörde çalışır ama geliştirme
    sırasında kullandığınız veritabanının aynısını açmalıdır. API anahtarı ve ntfy kanalı
    o veritabanında durur; farklı dosya açılırsa anahtarınız çalışmaz.
#>
param(
    [string]$PublishDir = (Join-Path $HOME '.atn/service'),
    [string]$DatabasePath,
    [int]$Port = 5130,

    # Bildirimdeki "görev ayrıntısına git" bağlantısının adresi. Yerel kurulumda panel
    # backend ile aynı adreste servis edilir; uzaktan erişilen bir kurulumda burayı
    # dışarıdan görünen adrese çevirin.
    [string]$PanelBaseUrl
)

$ErrorActionPreference = 'Stop'

# Windows Terminal "-WindowStyle Hidden" ayarını yok sayabiliyor; pencere görünürse ne olduğu belli olsun.
try { $Host.UI.RawUI.WindowTitle = 'AI Task Notifier - Backend' } catch { }
Write-Host "`n  AI TASK NOTIFIER - BACKEND" -ForegroundColor Green
Write-Host '  Yapay zekâ görev bildirimlerinin sunucusunu arka planda başlatır.'
Write-Host "  Bu pencere birkaç saniye içinde kendiliğinden kapanır, sunucu çalışmaya devam eder.`n" -ForegroundColor Yellow

if (-not $DatabasePath) {
    $repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
    $DatabasePath = Join-Path $repo 'backend/src/AiTaskNotifier.Api/data/aitasknotifier.db'
}

$exe = Join-Path $PublishDir 'AiTaskNotifier.Api.exe'
if (-not (Test-Path $exe)) {
    Write-Error "Yayımlanmış backend yok: $exe — önce scripts/service/install-autostart.ps1 çalıştırın."
}

# Port zaten dinleniyorsa çekil.
$listening = $null
try { $listening = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction Stop } catch { }
if ($listening) {
    Write-Host "  Zaten çalışıyor: http://localhost:$Port" -ForegroundColor Green
    Start-Sleep -Seconds 6
    exit 0
}

if (-not $PanelBaseUrl) { $PanelBaseUrl = "http://localhost:$Port" }

$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = "http://localhost:$Port"
$env:Persistence__ConnectionString = "Data Source=$DatabasePath"
$env:Panel__BaseUrl = $PanelBaseUrl

# Yerel servis Production ortamında ama düz HTTP dinliyor. Güvenli çerez varsayılanı açık
# kalırsa tarayıcı oturum çerezini hiç saklamaz ve panel hatasız biçimde giriş yaptırmaz:
# istek 200 döner, sonraki istek 401 olur. Taşınabilir sürüm aynı gerekçeyle bunu kapatıyor.
# Sunucuya açılan kurulumda (HTTPS) bu satır kullanılmaz — orada ayar varsayılanda kalmalı.
$env:Security__UseSecureCookies = 'false'

Start-Process -FilePath $exe -WorkingDirectory $PublishDir -WindowStyle Hidden

Write-Host "  Başlatıldı. Panel: $PanelBaseUrl" -ForegroundColor Green
Start-Sleep -Seconds 6
