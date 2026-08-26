<#
.SYNOPSIS
    Taşınabilir tek dosya sürüm üretir: AiTaskNotifier.exe.

.DESCRIPTION
    Çıktı, .NET kurulu olmayan bir Windows makinesinde çalışır. Yönetim paneli, varsayılan
    yapılandırma ve API aynı exe'nin içindedir; yanına yalnızca kullanım sırasında oluşan
    klasörler (data, logs) düşer.

    Adımlar:
      1. web/ derlenir (npm run build).
      2. Derleme çıktısı backend'in wwwroot'una kopyalanır; csproj oradan gömer.
      3. self-contained, tek dosya, sıkıştırılmış yayım alınır.
      4. Yayım klasöründeki artık dosyalar (pdb, xml) temizlenir, taşınabilir kip
         işareti ve agent script'leri eklenir.

    Kullanım:
      .\scripts\build-portable.ps1
      .\scripts\build-portable.ps1 -OutputDir D:\atn-portable -SkipWeb

.PARAMETER OutputDir
    Yayım klasörü. Varsayılan: <depo>\dist\portable

.PARAMETER Runtime
    Hedef çalışma zamanı tanımlayıcısı. Varsayılan: win-x64

.PARAMETER SkipWeb
    Web derlemesini atlar; wwwroot'ta önceki derleme duruyorsa onu kullanır.
#>
[CmdletBinding()]
param(
    [string]$OutputDir,
    [string]$Runtime = 'win-x64',
    [switch]$SkipWeb
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path $PSScriptRoot -Parent
$webDir = Join-Path $repo 'web'
$apiDir = Join-Path $repo 'backend/src/AiTaskNotifier.Api'
$wwwroot = Join-Path $apiDir 'wwwroot'

if (-not $OutputDir) { $OutputDir = Join-Path $repo 'dist/portable' }

function Write-Step($message) { Write-Host "`n==> $message" -ForegroundColor Cyan }

# npm ve dotnet ilerleme satırlarını stderr'e yazar. Windows PowerShell 5.1'de
# $ErrorActionPreference = 'Stop' iken bu satırlar sonlandırıcı hataya dönüşür ve derleme
# başarılı olsa bile script ölür. Yerel komutları bu sarmalayıcıdan geçiriyoruz: çıkış
# kodu tek doğruluk ölçütü.
function Invoke-Native {
    param([scriptblock]$Command, [string]$FailureMessage)

    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Command } finally { $ErrorActionPreference = $previous }

    if ($LASTEXITCODE -ne 0) { throw $FailureMessage }
}

# --- 1. Panel derlemesi ---------------------------------------------------------------
if (-not $SkipWeb) {
    Write-Step 'Panel derleniyor (npm run build)'

    Push-Location $webDir
    try {
        if (-not (Test-Path 'node_modules')) {
            Invoke-Native { npm install } 'npm install başarısız.'
        }

        Invoke-Native { npm run build } 'npm run build başarısız.'
    }
    finally { Pop-Location }
}

$distDir = Join-Path $webDir 'dist'
if (-not (Test-Path (Join-Path $distDir 'index.html'))) {
    throw "Panel derlemesi yok: $distDir — -SkipWeb kullandıysanız önce bir kez tam derleyin."
}

# --- 2. Paneli backend'e göm ----------------------------------------------------------
Write-Step 'Panel wwwroot altına kopyalanıyor'
if (Test-Path $wwwroot) { Remove-Item $wwwroot -Recurse -Force }
New-Item -ItemType Directory -Path $wwwroot -Force | Out-Null
Copy-Item (Join-Path $distDir '*') $wwwroot -Recurse -Force

# --- 3. Yayım -------------------------------------------------------------------------
Write-Step "Yayımlanıyor -> $OutputDir"
if (Test-Path $OutputDir) { Remove-Item $OutputDir -Recurse -Force }

# GenerateDocumentationFile=false: XML doküman dosyaları tek dosya paketine girmez,
# exe'nin yanında ayrı ayrı kalırdı. Karşılığında Swagger açıklamaları düşer — taşınabilir
# sürümün işi paneli çalıştırmak, API'yi belgelemek değil.
Invoke-Native {
    dotnet publish $apiDir `
        -c Release `
        -r $Runtime `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:GenerateDocumentationFile=false `
        -p:DebugType=none `
        -p:SatelliteResourceLanguages=en `
        -o $OutputDir
} 'dotnet publish başarısız.'

# --- 4. Çıktıyı sadeleştir ------------------------------------------------------------
Write-Step 'Çıktı sadeleştiriliyor'

# Yapılandırma gömülü; yanında duran kopyalar yalnızca kafa karıştırır. Kullanıcı isterse
# kendi appsettings.json'ını buraya koyup gömülü değerleri ezebilir.
# web.config yalnızca IIS barındırması için üretilir, staticwebassets manifesti ise panel
# gömülü olduğu için boştur. İkisi de taşınabilir çıktıda kafa karıştırıcı artıklar.
Get-ChildItem $OutputDir -File -Include '*.pdb', '*.xml', 'appsettings*.json', 'web.config', '*.staticwebassets.endpoints.json' -Recurse |
    Remove-Item -Force

# Taşınabilir kip işareti: exe, çalışma dizinini kendi klasörüne sabitler; kısayoldan ya da
# başka bir klasörden başlatıldığında veritabanı yine exe'nin yanında açılır.
Set-Content -Path (Join-Path $OutputDir 'atn.portable') -Value '' -NoNewline

Write-Step 'Agent script''leri kopyalanıyor'
$toolsDir = Join-Path $OutputDir 'agent-scripts'
New-Item -ItemType Directory -Path $toolsDir -Force | Out-Null
Copy-Item (Join-Path $repo 'scripts/atn.ps1') $toolsDir -Force
Copy-Item (Join-Path $repo 'scripts/atn.sh') $toolsDir -Force
Copy-Item (Join-Path $repo 'scripts/claude') $toolsDir -Recurse -Force
Copy-Item (Join-Path $repo 'scripts/README.md') $toolsDir -Force

# Kesinti gözcüsünün kurulum script'i de gitmeli: atn-watch.ps1 scripts/claude altında
# olduğu için zaten kopyalandı ama tek başına kurulamaz.
$serviceDir = Join-Path $toolsDir 'service'
New-Item -ItemType Directory -Path $serviceDir -Force | Out-Null
Copy-Item (Join-Path $repo 'scripts/service/install-watcher.ps1') $serviceDir -Force

$readme = @'
AI Task Notifier — taşınabilir sürüm
====================================

1. AiTaskNotifier.exe'yi çift tıklayın. Gerisini kendisi kurar:
      - panel açılır ve tarayıcıda gösterilir
      - API anahtarı ile ntfy konusu üretilir
      - hook'ların okuduğu ~/.atn/config yazılır
      - Claude Code kuruluysa hook'lar settings.json'a eklenir
      - oturum açılışında backend ve kesinti gözcüsü başlatılacak şekilde
        Görev Zamanlayıcı görevleri kaydedilir
2. Aynı klasörde oluşan ILK-CALISTIRMA.txt dosyasını açın: panel parolası, API
   anahtarı, ntfy konusu ve kurulum özeti orada. Bu dosya parola niteliğindedir;
   okuduktan sonra silin.
3. Telefonunuza ntfy uygulamasını kurup dosyadaki konuya abone olun.

Kurulum bir kez yapılır; exe'nin yanındaki atn.installed dosyası bunu işaretler.
Kurulumu hiç istemiyorsanız (ör. USB'den geçici çalıştırma):

    set ATN_SKIP_SETUP=1

Nelere dokunulur
----------------
~/.atn/config                       yalnızca dosya yoksa yazılır
~/.claude/settings.json             yalnızca ATN hook'u yoksa eklenir; önce
                                    settings.json.atn-yedek olarak yedeklenir
Görev Zamanlayıcı                   "AI Task Notifier" ve "AI Task Notifier Watcher"

Kesinti gözcüsü, durdurma düğmesine bastığınızda görevi kapatıp mor renkli
"Görev tamamlandı - Kullanıcı durdurdu" bildirimini gönderir; Claude Code kesintide
hiçbir hook çalıştırmadığı için bu boşluğu o kapatır.

Kaldırmak icin
--------------
    Unregister-ScheduledTask -TaskName "AI Task Notifier" -Confirm:$false
    Unregister-ScheduledTask -TaskName "AI Task Notifier Watcher" -Confirm:$false

ve bu klasörü silin.

Veriler nerede
--------------
data\   SQLite veritabanı (görevler, anahtarlar, bildirim ayarları)
logs\   günlük dosyaları, 7 gün saklanır

Klasörün tamamını kopyalarsanız görev geçmişiniz ve anahtarınız da taşınır.
Yalnızca exe'yi kopyalarsanız yeni makinede sıfırdan bir kurulum oluşur.

Ayarları değiştirme
-------------------
Varsayılan yapılandırma exe'nin içindedir. Değiştirmek için exe'nin yanına bir
appsettings.json koyun ya da ortam değişkeni verin:

    set Urls=http://localhost:6000
    set Notifications__Ntfy__Topic=kendi-gizli-konunuz

Kaldırma
--------
Klasörü silin. Sisteme hiçbir şey yazılmaz, kayıt defteri kullanılmaz.
'@

Set-Content -Path (Join-Path $OutputDir 'BENIOKU.txt') -Value $readme -Encoding UTF8

$exe = Join-Path $OutputDir 'AiTaskNotifier.Api.exe'
if (Test-Path $exe) {
    Rename-Item $exe 'AiTaskNotifier.exe'
    $exe = Join-Path $OutputDir 'AiTaskNotifier.exe'
}

$sizeMb = [math]::Round((Get-Item $exe).Length / 1MB, 1)

Write-Host ''
Write-Host "Bitti: $exe ($sizeMb MB)" -ForegroundColor Green
Write-Host "Klasör: $OutputDir"
Write-Host 'Taşımak için klasörün tamamını kopyalayın (BENIOKU.txt ve agent-scripts dahil).'
