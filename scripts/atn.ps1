<#
.SYNOPSIS
    AI Task Notifier komut satırı yardımcısı.

.DESCRIPTION
    Uzun süren işleri tek satırla kaydeder ve bitince telefona bildirim gönderir.

    Yapılandırma (öncelik sırasıyla):
      1. ATN_URL / ATN_KEY ortam değişkenleri
      2. ~/.atn/config dosyası   (URL=...  KEY=... satırları)

    Açık görevin kimliği çalışma dizinine göre ~/.atn/state altında tutulur;
    aynı klasörde açtığınız görevi sonraki komutlar kendiliğinden bulur.

.EXAMPLE
    atn start "Refactor" -Kind Refactor
    atn status tests_running
    atn done "38/38 test geçti"

.EXAMPLE
    atn fail "NullReferenceException" -File CustomerService.cs -Line 284
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('start', 'status', 'log', 'done', 'fail', 'cancel', 'notify', 'current', 'show', 'config')]
    [string]$Command,

    [Parameter(Position = 1, ValueFromRemainingArguments = $true)]
    [string[]]$Arguments,

    [string]$Kind,
    [string]$Level = 'Information',
    [string]$File,
    [int]$Line,
    [int]$Timeout = -1,
    [switch]$NoGit
)

$ErrorActionPreference = 'Stop'

# Windows konsolu varsayılan olarak UTF-8 değil; emoji ve Türkçe karakterler bozuk görünür.
try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch { }

$script:StateRoot = Join-Path $HOME '.atn'

function Get-AtnConfig {
    $url = $env:ATN_URL
    $key = $env:ATN_KEY
    $configPath = Join-Path $script:StateRoot 'config'

    if ((-not $url -or -not $key) -and (Test-Path $configPath)) {
        foreach ($line in Get-Content $configPath) {
            if ($line -match '^\s*#') { continue }
            if ($line -notmatch '=') { continue }

            $name, $value = $line -split '=', 2
            # Windows PowerShell UTF-8 dosyayı BOM ile yazar; BOM ilk anahtar adına yapışır.
            $name = $name.Trim([char]0xFEFF, ' ', "`t").ToUpperInvariant()
            $value = $value.Trim()

            if ($name -eq 'URL' -and -not $url) { $url = $value }
            if ($name -eq 'KEY' -and -not $key) { $key = $value }
        }
    }

    if (-not $url) { $url = 'http://localhost:5130' }

    if (-not $key) {
        throw "API anahtarı yok. 'atn config <anahtar>' çalıştırın veya ATN_KEY ortam değişkenini set edin."
    }

    return @{ Url = $url.TrimEnd('/'); Key = $key }
}

function Invoke-Atn {
    param(
        [string]$Method,
        [string]$Path,
        $Body
    )

    $config = Get-AtnConfig
    $headers = @{ 'X-Api-Key' = $config.Key }
    $uri = "$($config.Url)$Path"

    try {
        if ($null -eq $Body) {
            return Invoke-RestMethod -Method $Method -Uri $uri -Headers $headers
        }

        $json = $Body | ConvertTo-Json -Depth 6 -Compress
        return Invoke-RestMethod -Method $Method -Uri $uri -Headers $headers `
            -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($json))
    }
    catch {
        # Sunucu ProblemDetails döndüyse ham gövdeyi göstermek, HTTP kodundan daha faydalı.
        $detail = $_.ErrorDetails.Message
        if ($detail) { throw "API hatası: $detail" }
        throw
    }
}

# --- Açık görevin kimliği: çalışma dizinine göre saklanır ---

function Get-StatePath {
    $stateDir = Join-Path $script:StateRoot 'state'
    if (-not (Test-Path $stateDir)) { New-Item -ItemType Directory -Force -Path $stateDir | Out-Null }

    # SHA256::HashData yalnızca .NET 5+ ile geldi; Windows PowerShell 5.1 uyumu için
    # örnek tabanlı API kullanılıyor.
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes((Get-Location).Path))
    }
    finally { $sha.Dispose() }

    $hash = [BitConverter]::ToString($bytes).Replace('-', '').Substring(0, 16)
    return Join-Path $stateDir "$hash.id"
}

function Get-CurrentTaskId {
    $path = Get-StatePath
    if (-not (Test-Path $path)) {
        throw "Bu klasörde açık görev yok. Önce 'atn start <başlık>' çalıştırın."
    }
    return (Get-Content $path -Raw).Trim()
}

function Set-CurrentTaskId([string]$Id) { Set-Content -Path (Get-StatePath) -Value $Id -Encoding utf8 }
function Clear-CurrentTaskId { $path = Get-StatePath; if (Test-Path $path) { Remove-Item $path -Force } }

# --- Git bağlamı ---

function Get-GitContext {
    if ($NoGit) { return @{} }

    try {
        $root = git rev-parse --show-toplevel 2>$null
        if (-not $root) { return @{} }

        return @{
            project   = Split-Path $root -Leaf
            branch    = (git rev-parse --abbrev-ref HEAD 2>$null)
            commitSha = (git rev-parse HEAD 2>$null)
        }
    }
    catch { return @{} }
}

function Get-ChangedFileCount {
    if ($NoGit) { return $null }

    try {
        $changes = git status --porcelain 2>$null
        if ($null -eq $changes) { return $null }
        return @($changes).Count
    }
    catch { return $null }
}

# --- Komutlar ---

function Invoke-Start {
    $title = ($Arguments -join ' ').Trim()
    if (-not $title) { throw "Başlık zorunlu: atn start ""Refactor""" }

    $body = @{
        title       = $title
        machineName = $env:COMPUTERNAME
        agentName   = 'atn-cli'
    }

    foreach ($pair in (Get-GitContext).GetEnumerator()) {
        if ($pair.Value) { $body[$pair.Key] = $pair.Value }
    }

    if ($Kind) { $body.kind = $Kind }
    if ($Timeout -ge 0) { $body.timeoutMinutes = $Timeout }

    $task = Invoke-Atn -Method Post -Path '/api/tasks' -Body $body
    Set-CurrentTaskId $task.id

    Write-Host "▶ $($task.title)  [$($task.id)]"
}

function Invoke-Status {
    if (-not $Arguments) { throw "Durum zorunlu: atn status tests_running" }

    $body = @{ status = $Arguments[0] }
    if ($Arguments.Count -gt 1) { $body.message = ($Arguments[1..($Arguments.Count - 1)] -join ' ') }

    $task = Invoke-Atn -Method Post -Path "/api/tasks/$(Get-CurrentTaskId)/status" -Body $body
    Write-Host "→ $($task.status)"
}

function Invoke-Log {
    $message = ($Arguments -join ' ').Trim()
    if (-not $message) { throw "Mesaj zorunlu: atn log ""build başladı""" }

    Invoke-Atn -Method Post -Path "/api/tasks/$(Get-CurrentTaskId)/logs" `
        -Body @{ message = $message; level = $Level; source = 'atn-cli' } | Out-Null

    Write-Host "· $message"
}

function Complete-Task([bool]$Success) {
    $text = ($Arguments -join ' ').Trim()

    $body = @{ success = $Success }
    if ($Success -and $text) { $body.summary = $text }
    if (-not $Success) { $body.errorMessage = if ($text) { $text } else { 'Görev başarısız oldu.' } }
    if ($File) { $body.errorFile = $File }
    if ($Line -gt 0) { $body.errorLine = $Line }

    $changed = Get-ChangedFileCount
    if ($null -ne $changed) { $body.changedFileCount = $changed }

    $task = Invoke-Atn -Method Post -Path "/api/tasks/$(Get-CurrentTaskId)/complete" -Body $body
    Clear-CurrentTaskId

    $icon = if ($Success) { '🟢' } else { '🔴' }
    Write-Host "$icon $($task.status)  ($([math]::Round($task.durationMs / 1000.0, 1)) sn)"
}

function Invoke-Cancel {
    $reason = ($Arguments -join ' ').Trim()
    $body = @{}
    if ($reason) { $body.reason = $reason }

    Invoke-Atn -Method Post -Path "/api/tasks/$(Get-CurrentTaskId)/cancel" -Body $body | Out-Null
    Clear-CurrentTaskId
    Write-Host "⚫ iptal edildi"
}

function Invoke-Notify {
    if ($Arguments.Count -lt 1) { throw "Kullanım: atn notify ""Başlık"" ""Gövde""" }

    $title = $Arguments[0]
    $body = if ($Arguments.Count -gt 1) { $Arguments[1..($Arguments.Count - 1)] -join ' ' } else { $title }

    Invoke-Atn -Method Post -Path '/api/notifications' -Body @{ title = $title; body = $body } | Out-Null
    Write-Host "🔔 gönderildi"
}

function Invoke-Config {
    if (-not $Arguments) { throw "Kullanım: atn config <api-anahtari> [url]" }

    if (-not (Test-Path $script:StateRoot)) {
        New-Item -ItemType Directory -Force -Path $script:StateRoot | Out-Null
    }

    $url = if ($Arguments.Count -gt 1) { $Arguments[1] } else { 'http://localhost:5130' }
    Set-Content -Path (Join-Path $script:StateRoot 'config') -Encoding utf8 -Value @(
        "URL=$url"
        "KEY=$($Arguments[0])"
    )

    Write-Host "Yapılandırma kaydedildi: $(Join-Path $script:StateRoot 'config')"
}

switch ($Command) {
    'start'   { Invoke-Start }
    'status'  { Invoke-Status }
    'log'     { Invoke-Log }
    'done'    { Complete-Task $true }
    'fail'    { Complete-Task $false }
    'cancel'  { Invoke-Cancel }
    'notify'  { Invoke-Notify }
    'current' { Write-Host (Get-CurrentTaskId) }
    'show'    { Invoke-Atn -Method Get -Path "/api/tasks/$(Get-CurrentTaskId)" | ConvertTo-Json -Depth 6 }
    'config'  { Invoke-Config }
}
