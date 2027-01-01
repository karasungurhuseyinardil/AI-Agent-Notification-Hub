<#
.SYNOPSIS
    Claude Code hook köprüsü — oturumu AI Task Notifier görevine bağlar.

.DESCRIPTION
    Claude Code hook olayını stdin'den JSON olarak okur ve API'ye yansıtır.

    İki izleme kipi vardır; hangisinin çalışacağını settings.json'da hangi olayları
    kaydettiğiniz belirler:

      Prompt kipi (UserPromptSubmit kayıtlıysa)
        Yazdığınız her istem kendi görevini açar, görev başlığı istemin kendisidir.
        Açık görevin kimliği ~/.atn/state altında oturum başına tutulur; Notification
        ve Stop bu göreve işler.

      Oturum kipi (yalnızca SessionStart kayıtlıysa)
        Oturum başına tek görev açılır. Durum dosyası gerekmez: görev, oturum
        kimliğinden türeyen externalId ile açılır ve API idempotent olduğu için her
        olay aynı POST'u atıp mevcut görevi geri alabilir.

    Desteklenen olaylar:
      UserPromptSubmit  istem için yeni görev açar (prompt kipi)
      SessionStart      oturum görevi açar (oturum kipi)
      Notification      görevi Waiting yapar ve BİLDİRİM GÖNDERİR (Claude sizi bekliyor)
      Stop              görevi başarıyla kapatır ve bildirim gönderir
      StopFailure       görevi hatalı kapatır: tur API hatasıyla bitti
      Interrupt         görevi "Kullanıcı durdurdu" diye kapatır
      SessionEnd        görev hâlâ açıksa kapatır

    API kapalıyken olay kaybolmaz: istek ~/.atn/queue altına yazılır ve API'ye ulaşılan
    ilk olayda sırayla tekrar oynatılır. Görevler externalId ile idempotent açıldığı için
    tekrar oynatma kopya görev üretmez.

    Hook hiçbir koşulda oturumu bozmaz: tüm hatalar yutulur, çıkış kodu her zaman 0.

.NOTES
    Yapılandırma: ATN_URL / ATN_KEY ortam değişkenleri veya ~/.atn/config
    Teşhis günlüğü: ~/.atn/hook.log
#>
param()

$ErrorActionPreference = 'Stop'

# Olay JSON'u iki yoldan gelebilir:
#   - Claude Code hook'u ayrı bir süreç olarak çalıştırır  -> stdin yönlendirilir
#   - Elle test ederken PowerShell içinden pipe edilir      -> $input dolar
# İkisini de destekle; hiçbiri yoksa sessizce çık.
$raw = (@($input) | Out-String).Trim()

if (-not $raw -and [Console]::IsInputRedirected) {
    $raw = [Console]::In.ReadToEnd()
}

# PowerShell 5.1 stdin'i konsolun OEM kod sayfasıyla çözer (Türkçe Windows'ta ibm857);
# Claude Code olayı UTF-8 gönderdiği için "görev" -> "gÃ¶rev" olur ve görev başlıkları
# bozuk kaydedilir. Ham akışa erişmek mümkün değil — PowerShell stdin'i script çalışmadan
# önce tüketiyor — o yüzden çözümü geri sarıyoruz: karakterleri aynı kod sayfasıyla bayta
# çevirip UTF-8 olarak yeniden çözüyoruz. Girdi zaten doğruysa (ASCII ya da UTF-8 konsol)
# bu dönüşüm kimliktir; gerçekten OEM olan bir girdi ise UTF-8 çözümü hata verir ve özgün
# metin korunur.
if ($raw) {
    try { $raw = ([Text.UTF8Encoding]::new($false, $true)).GetString([Console]::InputEncoding.GetBytes($raw)) }
    catch { }
}

$AtnHome = Join-Path $HOME '.atn'
$AtnQueue = Join-Path $AtnHome 'queue'
$AtnLog = Join-Path $AtnHome 'hook.log'

# Kuyruk sınırsız büyümesin: API günlerce kapalı kalsa bile disk şişmesin.
$AtnQueueMaxItems = 200
$AtnQueueMaxAgeDays = 7

# Uzun işler saatlerce sürebilir; yine de sınır var: çöken oturumun görevi açık kalmasın.
$AtnTaskTimeoutMinutes = 720

function Write-AtnLog([string]$Message) {
    try {
        if (-not (Test-Path $AtnHome)) { New-Item -ItemType Directory -Path $AtnHome -Force | Out-Null }
        if ((Test-Path $AtnLog) -and (Get-Item $AtnLog).Length -gt 64KB) {
            $tail = Get-Content $AtnLog -Tail 100
            [IO.File]::WriteAllLines($AtnLog, $tail, [Text.UTF8Encoding]::new($false))
        }
        Add-Content -Path $AtnLog -Value ("{0} {1}" -f (Get-Date -Format 'o'), $Message) -Encoding UTF8
    }
    catch { }
}

function Get-AtnConfig {
    $url = $env:ATN_URL
    $key = $env:ATN_KEY
    $quota = $env:ATN_QUOTA
    $configPath = Join-Path $HOME '.atn/config'

    if (Test-Path $configPath) {
        foreach ($line in Get-Content $configPath) {
            if ($line -notmatch '=' -or $line -match '^\s*#') { continue }
            $name, $value = $line -split '=', 2
            switch ($name.Trim([char]0xFEFF, ' ', "`t").ToUpperInvariant()) {
                'URL' { if (-not $url) { $url = $value.Trim() } }
                'KEY' { if (-not $key) { $key = $value.Trim() } }
                'QUOTA' { if (-not $quota) { $quota = $value.Trim() } }
            }
        }
    }

    if (-not $key) { return $null }

    $resolved = ($(if ($url) { $url } else { 'http://localhost:5130' })).TrimEnd('/')

    # Uzak sunucuda zaman aşımı çok daha uzun olmalı. Ücretsiz barındırma katmanları
    # hareketsiz kalan uygulamayı uyutur; uyanış tek seferlik ama yarım dakikayı bulabilir.
    # Yerelde ise 10 saniye zaten fazlasıyla yeterli, uzun beklemek hook'u kilitler.
    $isLocal = $resolved -match '^https?://(localhost|127\.0\.0\.1|\[::1\])(:|/|$)'
    $timeout = if ($env:ATN_TIMEOUT_SEC) { [int]$env:ATN_TIMEOUT_SEC } elseif ($isLocal) { 10 } else { 60 }

    return @{ Url = $resolved; Key = $key; TimeoutSec = $timeout; Quota = ($quota -eq '1') }
}

function Invoke-Atn {
    param([hashtable]$Config, [string]$Method, [string]$Path, $Body)

    $json = $Body | ConvertTo-Json -Depth 6 -Compress

    return Invoke-RestMethod -Method $Method -Uri "$($Config.Url)$Path" `
        -Headers @{ 'X-Api-Key' = $Config.Key } `
        -ContentType 'application/json; charset=utf-8' `
        -Body ([Text.Encoding]::UTF8.GetBytes($json)) `
        -TimeoutSec $Config.TimeoutSec
}

function Get-AtnTaskByExternalId {
    param([hashtable]$Config, [string]$ExternalId)

    $encoded = [Uri]::EscapeDataString($ExternalId)

    return Invoke-RestMethod -Method Get -Uri "$($Config.Url)/api/tasks?externalId=$encoded&pageSize=1" `
        -Headers @{ 'X-Api-Key' = $Config.Key } `
        -TimeoutSec $Config.TimeoutSec
}

# API'ye hiç ulaşılamadı mı, yoksa ulaşıldı da hata mı döndü? Ayrım kritik: ulaşılamayan
# istek kuyrukta beklemeli, 400/404 gibi kalıcı hatalar ise düşmeli.
function Test-AtnUnreachable($ErrorRecord) {
    $exception = $ErrorRecord.Exception

    while ($exception) {
        if ($exception -is [Net.WebException]) { return ($null -eq $exception.Response) }
        if ($exception -is [Net.Sockets.SocketException]) { return $true }
        $exception = $exception.InnerException
    }

    return $false
}

function Add-AtnQueueItem([string]$Method, [string]$Path, $Body) {
    if (-not (Test-Path $AtnQueue)) { New-Item -ItemType Directory -Path $AtnQueue -Force | Out-Null }

    # Dosya adı sıralamayı taşır: 13 haneli unix ms sözlük sırasında da kronolojiktir.
    $name = '{0}-{1}.json' -f `
        [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds(), `
        [guid]::NewGuid().ToString('N').Substring(0, 8)

    $item = @{ method = $Method; path = $Path; body = $Body }
    $json = $item | ConvertTo-Json -Depth 8 -Compress
    [IO.File]::WriteAllText((Join-Path $AtnQueue $name), $json, [Text.UTF8Encoding]::new($false))

    # Taşma ve bayatlama temizliği.
    $stale = [DateTimeOffset]::UtcNow.AddDays(-$AtnQueueMaxAgeDays).UtcDateTime
    $files = @(Get-ChildItem $AtnQueue -Filter '*.json' -ErrorAction SilentlyContinue | Sort-Object Name)

    foreach ($file in $files) {
        if ($file.LastWriteTimeUtc -lt $stale) { Remove-Item $file.FullName -Force -ErrorAction SilentlyContinue }
    }

    $files = @(Get-ChildItem $AtnQueue -Filter '*.json' -ErrorAction SilentlyContinue | Sort-Object Name)
    if ($files.Count -gt $AtnQueueMaxItems) {
        $files[0..($files.Count - $AtnQueueMaxItems - 1)] |
            ForEach-Object { Remove-Item $_.FullName -Force -ErrorAction SilentlyContinue }
    }
}

# İsteği dener; API'ye ulaşılamıyorsa kuyruğa alıp $null döner. Çağıranlar dönen değerin
# $null olabileceğini varsaymalı.
function Invoke-AtnOrQueue {
    param([hashtable]$Config, [string]$Method, [string]$Path, $Body)

    try {
        return Invoke-Atn -Config $Config -Method $Method -Path $Path -Body $Body
    }
    catch {
        if (Test-AtnUnreachable $_) {
            Add-AtnQueueItem -Method $Method -Path $Path -Body $Body
            $msg = $_.Exception.Message
            Write-AtnLog "kuyruga alindi: $Method $Path ($msg)"
            return $null
        }

        $msg = $_.Exception.Message
        Write-AtnLog "kalici hata: $Method $Path — $msg"
        return $null
    }
}

# Kuyruktaki istek, görevi henüz kimliği bilinmeyen bir kayda gönderiyor olabilir.
# O yüzden yol '{{ext:<externalId>}}' işaretçisi taşır; işaretçi, aynı kuyrukta daha
# önce gelen oluşturma isteğinin yanıtından çözülür. Oluşturma isteği daha önceki bir turda
# gönderilmişse (API arada yine kapandıysa) yanıtı artık elde yoktur; o zaman API'ye sorulur,
# yoksa kapatma isteği düşer ve görev sonsuza dek açık kalırdı.
#   yol   -> çözüldü
#   ''    -> görev yok, kayıt düşürülebilir
#   $null -> API yanıt vermedi, kayıt beklemeli
function Resolve-AtnQueuePath([hashtable]$Config, [string]$Path, [hashtable]$Ids) {
    $match = [regex]::Match($Path, '\{\{ext:(?<key>[^}]+)\}\}')
    if (-not $match.Success) { return $Path }

    $key = $match.Groups['key'].Value
    if (-not $Ids.ContainsKey($key)) {
        $id = Find-AtnTaskId $Config $key
        if (-not $id) { return $id }
        $Ids[$key] = $id
    }

    return $Path.Replace($match.Value, $Ids[$key])
}

# Kuyruğu sırayla oynatır. İlk "ulaşılamıyor" hatasında durur: sıra korunmalı, yoksa
# görev kapatma isteği kendisinden önceki oluşturma isteğinden önce gidebilir.
function Sync-AtnQueue([hashtable]$Config) {
    if (-not (Test-Path $AtnQueue)) { return }

    $files = @(Get-ChildItem $AtnQueue -Filter '*.json' -ErrorAction SilentlyContinue | Sort-Object Name)
    if ($files.Count -eq 0) { return }

    $ids = @{}
    $sent = 0

    foreach ($file in $files) {
        try { $item = [IO.File]::ReadAllText($file.FullName) | ConvertFrom-Json }
        catch {
            Remove-Item $file.FullName -Force -ErrorAction SilentlyContinue   # bozuk dosya
            continue
        }

        $path = Resolve-AtnQueuePath $Config $item.path $ids
        if ($null -eq $path) {
            Write-AtnLog "kuyruk bekliyor $($files.Count - $sent) kayit: gorev kimligi sorulamadi"
            return
        }
        if (-not $path) {
            $itemPath = $item.path
            Write-AtnLog "kuyruk kaydi cozulemedi, dusuruldu: $itemPath"
            Remove-Item $file.FullName -Force -ErrorAction SilentlyContinue
            continue
        }

        try {
            $response = Invoke-Atn -Config $Config -Method $item.method -Path $path -Body $item.body
        }
        catch {
            if (Test-AtnUnreachable $_) {
                $rem = $files.Count - $sent
                Write-AtnLog "kuyruk bekliyor ${rem} kayit: API kapali"
                return
            }

            $m = $item.method
            $err = $_.Exception.Message
            Write-AtnLog "kuyruk kaydi kalici hata aldi, dusuruldu: $m $path — $err"
            Remove-Item $file.FullName -Force -ErrorAction SilentlyContinue
            continue
        }

        # Oluşturma isteğinin yanıtı, sonraki kayıtların işaretçisini çözer.
        if ($item.body.externalId -and $response.id) { $ids[[string]$item.body.externalId] = [string]$response.id }

        Remove-Item $file.FullName -Force -ErrorAction SilentlyContinue
        $sent++
    }

    if ($sent -gt 0) { Write-AtnLog "kuyruktan $sent kayit gonderildi" }
}

# Prompt kipinde açık görevin kimliği oturum başına bir dosyada tutulur; Notification ve
# Stop olayları "hangi görev" sorusunu buradan yanıtlar.
function Get-PromptStatePath([string]$SessionId) {
    # -creplace (harf duyarlı) şart: -replace harf duyarsızdır ve eşleştirmeyi geçerli
    # kültüre göre yapar. Türkçe kültürde büyük 'I' küçük harfe noktasız 'ı' (U+0131)
    # dönüştüğü için [A-Za-z] aralığının dışında sayılır ve alt çizgiyle değiştirilir:
    # 'KESINTI' -> 'KES_NT_'. Aynı oturum kimliği iki farklı dosya adına çözülürse görev
    # bulunamaz ve sonsuza dek açık kalır.
    $safe = ($SessionId -creplace '[^A-Za-z0-9._-]', '_')
    $directory = Join-Path $AtnHome 'state'

    if (-not (Test-Path $directory)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }

    return Join-Path $directory "claude-$safe.task"
}

# Durum dosyası görev kimliğini, externalId'yi ve transcript imlecini tutar: API kapalıyken
# görev oluşturulamadığı için kimlik henüz yoktur, ama externalId zaten bellidir ve sonraki
# istekler ona işaretçiyle bağlanabilir. usageLine, bu göreve kadar sayılmış transcript
# satırıdır — bir sonraki görev oradan devam eder.
function Get-PromptState([string]$SessionId) {
    $path = Get-PromptStatePath $SessionId
    if (-not (Test-Path $path)) { return $null }

    $value = ([IO.File]::ReadAllText($path)).Trim()
    if (-not $value) { return $null }

    # Eski kurulumlar dosyaya düz görev kimliği yazıyordu; okumaya devam et.
    if ($value -notlike '{*') { return @{ taskId = $value; externalId = $null; usageLine = 0 } }

    try {
        $parsed = $value | ConvertFrom-Json
        return @{
            taskId     = [string]$parsed.taskId
            externalId = [string]$parsed.externalId
            usageLine  = [int](ToLong $parsed.usageLine)
        }
    }
    catch { return $null }
}

# externalId'den canlı kimlik arar.
#   kimlik  -> görev var
#   ''      -> API yanıt verdi, görev yok (silinmiş ya da hiç oluşmamış)
#   $null   -> API'ye ulaşılamadı, karar verilemez
function Find-AtnTaskId([hashtable]$Config, [string]$ExternalId) {
    try {
        $result = Get-AtnTaskByExternalId -Config $Config -ExternalId $ExternalId
        return [string](@($result.items) | Select-Object -First 1).id
    }
    catch {
        if (Test-AtnUnreachable $_) { return $null }
        Write-AtnLog "externalId aranamadi: $ExternalId — $($_.Exception.Message)"
        return $null
    }
}

# Görevi yol içinde nasıl adresleyeceğimiz: kimlik varsa kimlik, yoksa kuyrukta
# çözülecek işaretçi.
#
# Kritik durum: görev API kapalıyken kuyruğa alındıysa durum dosyasında kimlik yoktur.
# Kuyruk bu arada boşalmış (görev gerçekten oluşmuş) olabilir; işaretçiyi düz metin
# olarak göndermek 404 verir ve görev sonsuza dek açık kalır. O yüzden önce canlı arama
# yapılır ve durum dosyası gerçek kimlikle tamir edilir.
function Get-PromptTaskRef([string]$SessionId) {
    $state = Get-PromptState $SessionId
    if (-not $state) { return $null }
    if ($state.taskId) { return $state.taskId }
    if (-not $state.externalId) { return $null }

    $resolved = Find-AtnTaskId $config $state.externalId

    if ($resolved) {
        Set-PromptState $SessionId $resolved $state.externalId $state.usageLine
        return $resolved
    }

    # API'ye ulaşılamadı: istek kuyruğa düşsün, işaretçi orada çözülür.
    if ($null -eq $resolved) { return "{{ext:$($state.externalId)}}" }

    # API yanıt verdi ama görev yok: adreslenecek bir şey kalmamış.
    Write-AtnLog "durum dosyasindaki gorev bulunamadi, birakildi: $($state.externalId)"
    Clear-PromptState $SessionId
    return $null
}

function Set-PromptState([string]$SessionId, [string]$TaskId, [string]$ExternalId, [int]$UsageLine = 0) {
    $json = @{ taskId = $TaskId; externalId = $ExternalId; usageLine = $UsageLine } | ConvertTo-Json -Compress
    [IO.File]::WriteAllText((Get-PromptStatePath $SessionId), $json, [Text.UTF8Encoding]::new($false))
}

function Clear-PromptState([string]$SessionId) {
    $path = Get-PromptStatePath $SessionId
    if (Test-Path $path) { Remove-Item $path -Force -ErrorAction SilentlyContinue }
}

# Claude Code, arka plandaki bir iş bitince <task-notification>, bir alt ajan yazınca
# <agent-message from="..."> ile başlayan metni istem gibi yollar. Onu kullanıcı yazmadı:
# görev açmamalı, telefona bildirim düşürmemeli, açık görevi de kapatmamalıdır.
function Test-BackgroundPrompt([string]$Prompt) {
    return $Prompt -cmatch '^\s*<(task-notification>|agent-message\s)'
}

# Açık görev yokken gelen arka plan turunun işareti. Stop bunu görünce sessizce geçer;
# işaret olmasa Resolve-TaskRef bomboş bir "Claude Code oturumu" görevi açıp bildirirdi.
function Get-BackgroundMarkerPath([string]$SessionId) {
    return [IO.Path]::ChangeExtension((Get-PromptStatePath $SessionId), '.background')
}

# İşaret vardıysa siler ve $true döner.
function Clear-BackgroundMarker([string]$SessionId) {
    $path = Get-BackgroundMarkerPath $SessionId
    if (-not (Test-Path -LiteralPath $path)) { return $false }

    Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
    return $true
}

# Görev listesi tek satır gösterir: istemi tek satıra indir ve makul bir yerden kes.
#
# Adresler alan adına indirgenir. Tam URL başlıkta iki işi birden bozuyordu: telefon
# bildiriminde bağlantı olarak işaretlenip başlığı dört satıra sarıyor, kalan sınırlı
# karakteri de istemin asıl cümlesinden çalıyordu. İstemin tamamı zaten description
# alanında duruyor, başlıkta alan adı yeterli.
function Get-PromptTitle([string]$Prompt) {
    if (-not $Prompt) { return 'Claude Code istemi' }

    $single = ($Prompt -replace '\s+', ' ').Trim()
    $single = [regex]::Replace($single, 'https?://(?:www\.)?([^/\s]+)\S*', '$1')
    $single = $single.Trim()
    if (-not $single) { return 'Claude Code istemi' }

    return $(if ($single.Length -le 60) { $single } else { $single.Substring(0, 57).TrimEnd() + '...' })
}

# Claude Code oturum kaydını (transcript, JSONL) okuyup token tüketimini toplar.
#
# Neden satır imleci: prompt kipinde her istem ayrı bir görevdir, ama transcript oturum
# boyunca tek dosyadır. İmleç olmadan her görev oturumun başından itibaren her şeyi
# sayar ve toplamlar katlanarak şişer.
#
# Neden message.id ile tekilleştirme: aynı yanıt transcript'e birden fazla satır olarak
# yazılabiliyor (ölçülen bir oturumda 129 usage satırına karşılık 73 benzersiz yanıt).
# Tekilleştirilmezse tüketim neredeyse iki katı raporlanır.
function Get-TranscriptUsage {
    param([string]$Path, [int]$FromLine = 0)

    $usage = [ordered]@{
        input         = [long]0
        output        = [long]0
        cacheCreation = [long]0
        cacheRead     = [long]0
        model         = $null
        lineCount     = $FromLine
        hasData       = $false
    }

    if (-not $Path -or -not (Test-Path -LiteralPath $Path)) { return $usage }

    try { $lines = [IO.File]::ReadAllLines($Path, [Text.UTF8Encoding]::new($false)) }
    catch { return $usage }

    $usage.lineCount = $lines.Length
    if ($FromLine -ge $lines.Length) { return $usage }

    $seen = @{}

    for ($index = $FromLine; $index -lt $lines.Length; $index++) {
        $line = $lines[$index]

        # Satır başına ConvertFrom-Json pahalı; token taşımayan satırları ucuz ele.
        if (-not $line -or $line.IndexOf('"usage"', [StringComparison]::Ordinal) -lt 0) { continue }

        try { $entry = $line | ConvertFrom-Json }
        catch { continue }

        $message = $entry.message
        if (-not $message -or -not $message.usage) { continue }

        $id = [string]$message.id
        if ($id) {
            if ($seen.ContainsKey($id)) { continue }
            $seen[$id] = $true
        }

        $counters = $message.usage
        $usage.input += (ToLong $counters.input_tokens)
        $usage.output += (ToLong $counters.output_tokens)
        $usage.cacheCreation += (ToLong $counters.cache_creation_input_tokens)
        $usage.cacheRead += (ToLong $counters.cache_read_input_tokens)
        $usage.hasData = $true

        if ($message.model) { $usage.model = [string]$message.model }
    }

    return $usage
}

function ToLong($Value) {
    if ($null -eq $Value) { return [long]0 }
    try { return [long]$Value } catch { return [long]0 }
}

function Resolve-TranscriptPath {
    param([string]$Path, [string]$SessionId)

    if ($Path) {
        if ($Path -match '^\/([a-zA-Z])\/(.*)') {
            $Path = "$($Matches[1]):/$($Matches[2])" -replace '\/', '\'
        }
        if (Test-Path -LiteralPath $Path) { return $Path }
    }

    if (-not $SessionId) { return $null }

    $claudeDir = Join-Path $HOME '.claude'
    if (-not (Test-Path $claudeDir)) { return $null }

    $found = Get-ChildItem -Path $claudeDir -Recurse -Filter "$SessionId.jsonl" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { return $found.FullName }

    return $null
}

# Claude aboneliğinin doluluk oranı. Varsayılan KAPALI: Claude Code'un oturum belirtecini
# okuyup Anthropic'in belgelenmemiş bir uç noktasına gönderir. Kullanıcı bunu bilerek açmalı
# (~/.atn/config içinde QUOTA=1 ya da ATN_QUOTA=1). Belirteç ATN sunucusuna hiç gitmez.
function Get-AnthropicUsageQuota {
    if (-not $config.Quota) { return $null }

    $credFile = Join-Path $HOME '.claude\.credentials.json'
    if (-not (Test-Path $credFile)) { return $null }

    try {
        $rawJson = [IO.File]::ReadAllText($credFile, [Text.UTF8Encoding]::new($false))
        $creds = $rawJson | ConvertFrom-Json
        $oauth = $creds.claudeAiOauth
        if (-not $oauth) { return $null }
        $token = $oauth.accessToken
        if (-not $token) { $token = $oauth.token }
        if (-not $token) { return $null }

        $headers = @{
            'Authorization' = "Bearer $token"
            'User-Agent'    = 'AiTaskNotifier/1.0'
            'Accept'        = 'application/json'
            'anthropic-beta' = 'oauth-2025-04-20'
        }

        $res = Invoke-RestMethod -Uri 'https://api.anthropic.com/api/oauth/usage' -Headers $headers -TimeoutSec 5
        if (-not $res) { return $null }

        $meta = @{}
        if ($null -ne $res.five_hour -and $null -ne $res.five_hour.utilization) {
            $meta['sessionLimitPercent'] = [string][Math]::Round([double]$res.five_hour.utilization)
            if ($res.five_hour.resets_at) {
                $meta['sessionResetsAt'] = [string]$res.five_hour.resets_at
            }
        }
        if ($null -ne $res.seven_day -and $null -ne $res.seven_day.utilization) {
            $meta['weeklyLimitPercent'] = [string][Math]::Round([double]$res.seven_day.utilization)
            if ($res.seven_day.resets_at) {
                $meta['weeklyResetsAt'] = [string]$res.seven_day.resets_at
            }
        }

        if ($meta.Count -gt 0) { return $meta }
    }
    catch { }

    return $null
}

# Token alanlarını istek gövdesine ekler. Hiç veri yoksa alanları hiç koymaz: backend
# null gelen alanı "dokunma" olarak yorumluyor, sıfır göndermek mevcut değeri ezerdi.
function Add-UsageFields([hashtable]$Body, $Usage) {
    if (-not $Usage -or -not $Usage.hasData) { return }

    $Body.inputTokens = $Usage.input
    $Body.outputTokens = $Usage.output
    $Body.cacheCreationTokens = $Usage.cacheCreation
    $Body.cacheReadTokens = $Usage.cacheRead
}

function Add-QuotaMetadata([hashtable]$Body) {
    $quota = Get-AnthropicUsageQuota
    if (-not $quota -or $quota.Count -eq 0) { return }

    if (-not $Body.ContainsKey('metadata') -or -not $Body.metadata) {
        $Body['metadata'] = @{}
    }

    foreach ($key in $quota.Keys) {
        $Body.metadata[$key] = $quota[$key]
    }
}

function Get-GitContext([string]$WorkingDirectory) {
    $context = @{}

    if (-not $WorkingDirectory -or -not (Test-Path $WorkingDirectory)) { return $context }

    Push-Location $WorkingDirectory
    try {
        $root = git rev-parse --show-toplevel 2>$null
        if ($root) {
            $context.project = Split-Path $root -Leaf
            $branch = git rev-parse --abbrev-ref HEAD 2>$null
            $commit = git rev-parse HEAD 2>$null
            if ($branch) { $context.branch = $branch }
            if ($commit) { $context.commitSha = $commit }

            # Uzak adres panelde commit ve dal bağlantısına çevrilir. Ham hâliyle
            # gönderiliyor (SSH ya da HTTPS); tarayıcı adresine sunucu çeviriyor,
            # böylece kural tek yerde durur.
            $remote = git remote get-url origin 2>$null
            if ($remote) { $context.repositoryUrl = $remote.Trim() }

            $changes = git status --porcelain 2>$null
            $context.changedFileCount = @($changes).Where({ $_ }).Count
        }
    }
    catch { }
    finally { Pop-Location }

    return $context
}

# Uzak adres ve PR numarası görev alanı değil, metadata: sağlayıcıya özgü bilgiler şemaya
# girmesin diye. gh CLI kuruluysa dalın açık PR'ı sorulur; yoksa numara hiç gönderilmez.
function Add-RepositoryMetadata([hashtable]$Body, [hashtable]$Git, [string]$WorkingDirectory) {
    if ($Git.repositoryUrl) {
        if (-not $Body.ContainsKey('metadata') -or -not $Body.metadata) { $Body['metadata'] = @{} }
        $Body.metadata['repositoryUrl'] = $Git.repositoryUrl
    }

    if (-not $WorkingDirectory -or -not (Test-Path $WorkingDirectory)) { return }
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { return }

    Push-Location $WorkingDirectory
    try {
        $number = gh pr view --json number --jq .number 2>$null
        if ($number -and $number -match '^\d+$') {
            if (-not $Body.ContainsKey('metadata') -or -not $Body.metadata) { $Body['metadata'] = @{} }
            $Body.metadata['pullRequestNumber'] = [string]$number
        }
    }
    catch { }
    finally { Pop-Location }
}

try {
    if (-not $raw) { exit 0 }

    $payload = $raw | ConvertFrom-Json
    $config = Get-AtnConfig
    if (-not $config) { exit 0 }   # yapılandırılmamış: sessizce çekil

    $event = $payload.hook_event_name
    $sessionId = $payload.session_id
    $workingDirectory = $payload.cwd
    $transcriptPath = [string]$payload.transcript_path
    $transcriptPath = Resolve-TranscriptPath $transcriptPath $sessionId
    if (-not $sessionId) { exit 0 }

    $git = Get-GitContext $workingDirectory
    $changedFileCount = $git.changedFileCount
    $git.Remove('changedFileCount') | Out-Null

    # Uzak adres görev alanı değil metadata; gövdeye alan olarak kopyalanmasın.
    $repository = @{}
    if ($git.repositoryUrl) { $repository.repositoryUrl = $git.repositoryUrl }
    $git.Remove('repositoryUrl') | Out-Null

    # Önce birikmiş kuyruğu boşalt: API yeni ayağa kalkmışsa kaçan olaylar bu olayla
    # birlikte sisteme düşsün.
    Sync-AtnQueue $config

    # Oturum görevini açar ya da mevcut olanı geri alır (aynı externalId ikinci görev açmaz).
    function New-SessionTask {
        # Proje adı bildirim başlığına zaten önek olarak eklenir; burada tekrarlama.
        $body = @{
            title          = 'Claude Code oturumu'
            externalId     = "claude-$sessionId"
            agentName      = 'claude-code'
            machineName    = $env:COMPUTERNAME
            kind           = 'CodeGeneration'
            timeoutMinutes = $AtnTaskTimeoutMinutes
        }

        foreach ($pair in $git.GetEnumerator()) {
            if ($pair.Value) { $body[$pair.Key] = $pair.Value }
        }

        Add-RepositoryMetadata $body $repository $workingDirectory
        Add-QuotaMetadata $body

        return Invoke-AtnOrQueue -Config $config -Method Post -Path '/api/tasks' -Body $body
    }

    # Notification ve Stop için "hangi görev": önce prompt kipinin açık görevi,
    # yoksa oturum kipine düş. API kapalıysa kimlik yerine kuyrukta çözülecek
    # işaretçi döner.
    function Resolve-TaskRef {
        $existing = Get-PromptTaskRef $sessionId
        if ($existing) { return $existing }

        $session = New-SessionTask
        if ($session -and $session.id) { return [string]$session.id }

        return "{{ext:claude-$sessionId}}"
    }

    switch ($event) {
        'UserPromptSubmit' {
            $prompt = [string]$payload.prompt

            if (Test-BackgroundPrompt $prompt) {
                # Açık görev varsa tur ona aittir: Stop onu her zamanki gibi kapatır.
                if (-not (Get-PromptState $sessionId)) {
                    [IO.File]::WriteAllText((Get-BackgroundMarkerPath $sessionId), '')
                }
                exit 0
            }

            Clear-BackgroundMarker $sessionId | Out-Null

            # Her istem kendi görevini açar; başlık istemin kendisi olur.
            $externalId = "claude-$sessionId-$([DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds())"
            $description = if ($prompt.Length -gt 3900) { $prompt.Substring(0, 3900) + '...' } else { $prompt }

            $body = @{
                title          = Get-PromptTitle $prompt
                description    = $description
                externalId     = $externalId
                agentName      = 'claude-code'
                machineName    = $env:COMPUTERNAME
                kind           = 'CodeGeneration'
                timeoutMinutes = $AtnTaskTimeoutMinutes
                notify         = $true    # madde alındı bildirimi
            }

            foreach ($pair in $git.GetEnumerator()) {
                if ($pair.Value) { $body[$pair.Key] = $pair.Value }
            }

            Add-RepositoryMetadata $body $repository $workingDirectory
            Add-QuotaMetadata $body

            # Önceki istemin transcript imleci: yeni görev oradan sayılmaya başlar.
            $previousState = Get-PromptState $sessionId
            $cursor = if ($previousState) { $previousState.usageLine } else { 0 }
            $usage = Get-TranscriptUsage $transcriptPath $cursor

            # Önceki istem hâlâ açıksa kapat: tek oturumda üst üste açık görev birikmesin.
            # Görev elle silinmiş olabilir; hata yeni istemi engellemez.
            $previous = Get-PromptTaskRef $sessionId
            if ($previous) {
                $close = @{ success = $true; summary = 'Yeni istem geldi.'; notify = $false }
                Add-UsageFields $close $usage

                Invoke-AtnOrQueue -Config $config -Method Post -Path "/api/tasks/$previous/complete" `
                    -Body $close | Out-Null
            }

            if ($usage.model) { $body.aiModel = $usage.model }

            # API kapalıysa $task $null gelir ama istek kuyrukta durur: kimliği boş
            # bırakıp externalId'yi sakla, sonraki olaylar işaretçiyle bağlansın.
            $task = Invoke-AtnOrQueue -Config $config -Method Post -Path '/api/tasks' -Body $body
            Set-PromptState $sessionId ([string]$task.id) $externalId $usage.lineCount
        }

        'SessionStart' { New-SessionTask | Out-Null }

        'Notification' {
            # Claude izin ya da girdi bekliyor — telefonu titretmenin tam yeri.
            $message = if ($payload.message) { [string]$payload.message } else { 'Claude girdi bekliyor.' }

            # Arka plan turu kullanıcıyı çağırdıysa artık sessiz değildir: Stop, burada
            # açılan görevi kapatabilsin.
            Clear-BackgroundMarker $sessionId | Out-Null

            Invoke-AtnOrQueue -Config $config -Method Post -Path "/api/tasks/$(Resolve-TaskRef)/status" -Body @{ status = 'Waiting'; message = $message; notify = $true } | Out-Null
        }

        'Stop' {
            if (Clear-BackgroundMarker $sessionId) { exit 0 }

            $state = Get-PromptState $sessionId
            $cursor = if ($state) { $state.usageLine } else { 0 }
            $taskRef = Resolve-TaskRef

            # Özet bilerek boş: "Madde bitti." bildirimde durum satırının altına ikinci kez
            # "tamamlandı" yazmaktan başka bir şey yapmıyordu.
            $complete = @{ success = $true }
            if ($null -ne $changedFileCount) { $complete.changedFileCount = $changedFileCount }

            Add-UsageFields $complete (Get-TranscriptUsage $transcriptPath $cursor)
            Add-QuotaMetadata $complete

            Invoke-AtnOrQueue -Config $config -Method Post -Path "/api/tasks/$taskRef/complete" -Body $complete | Out-Null
            Clear-PromptState $sessionId
        }

        'StopFailure' {
            # Tur API hatasıyla bitti (kota, sunucu hatası, oturum düşmesi): Stop çalışmaz.
            if (Clear-BackgroundMarker $sessionId) { exit 0 }

            $state = Get-PromptState $sessionId
            $cursor = if ($state) { $state.usageLine } else { 0 }
            $taskRef = Resolve-TaskRef

            $reason = if ($payload.error) { [string]$payload.error } else { 'unknown' }
            $detail = if ($payload.last_assistant_message) { [string]$payload.last_assistant_message } else { [string]$payload.error_details }
            $message = "Claude API hatası ($reason)"
            if ($detail) { $message += ": $detail" }
            if ($message.Length -gt 1000) { $message = $message.Substring(0, 1000) }

            $complete = @{ success = $false; errorMessage = $message }
            if ($null -ne $changedFileCount) { $complete.changedFileCount = $changedFileCount }

            Add-UsageFields $complete (Get-TranscriptUsage $transcriptPath $cursor)
            Add-QuotaMetadata $complete

            Invoke-AtnOrQueue -Config $config -Method Post -Path "/api/tasks/$taskRef/complete" -Body $complete | Out-Null
            Clear-PromptState $sessionId

            # Claude Code kota açılınca tura kendiliğinden devam edebilir. O turun Stop'u
            # sessiz geçmeli: yoksa boş bir görev açıp tüketimi baştan sayardı.
            [IO.File]::WriteAllText((Get-BackgroundMarkerPath $sessionId), '')
        }

        { $_ -in 'Interrupt', 'UserInterrupt' } {
            # Interrupt'ı yeni Claude Code sürümleri kendisi yollar. UserInterrupt'ı
            # atn-watch.ps1 üretir: eski sürümler kesintide hiçbir hook çalıştırmıyor, gözcü
            # transcript'e düşen "[Request interrupted by user]" satırını arıyor. İkisi birden
            # gelirse ikincisi açık görev bulamaz ve sessizce çıkar.
            if ($event -eq 'Interrupt') {
                Write-AtnLog "kesinti olayi: kaynak=$($payload.source) neden=$($payload.reason) yol=$($payload.via)"
            }

            # Resolve-TaskRef bilerek kullanılmıyor: açık bir istem görevi yoksa o çağrı
            # bomboş bir "Claude Code oturumu" görevi açar ve anında kapatırdı.
            $taskRef = Get-PromptTaskRef $sessionId
            if (-not $taskRef) { exit 0 }

            $state = Get-PromptState $sessionId
            $cursor = if ($state) { $state.usageLine } else { 0 }

            # interruptedByUser bildirimin rengini ve ilk satırını belirler; özet panelde
            # okunur. Durum yine Succeeded: iş yarıda kesilse de o ana kadar yapılanlar
            # geçerlidir, başarısız işaretlemek yanıltıcı olurdu.
            $complete = @{ success = $true; summary = 'Kullanıcı durdurdu.'; interruptedByUser = $true }
            if ($null -ne $changedFileCount) { $complete.changedFileCount = $changedFileCount }

            Add-UsageFields $complete (Get-TranscriptUsage $transcriptPath $cursor)
            Add-QuotaMetadata $complete

            Invoke-AtnOrQueue -Config $config -Method Post -Path "/api/tasks/$taskRef/complete" `
                -Body $complete | Out-Null

            Clear-PromptState $sessionId
        }

        'SessionEnd' {
            Clear-BackgroundMarker $sessionId | Out-Null

            # Kapanışta YENİ görev açılmaz. Stop az önce maddeyi kapatıp durum dosyasını
            # sildiyse, Resolve-TaskRef burada boş bir "Claude Code oturumu" görevi açar,
            # transcript'i imleçsiz baştan sayar ve aynı tüketimi ikinci kez raporlar
            # (ölçüldü: 26.2k madde -> "Bugün: 52.4k"). Kapatılacak bir görev yoksa
            # SessionEnd sessizce geçer.
            $state = Get-PromptState $sessionId
            $cursor = if ($state) { $state.usageLine } else { 0 }

            $taskRef = Get-PromptTaskRef $sessionId
            if (-not $taskRef) {
                # Oturum kipi: SessionStart'ın açtığı görev varsa onu kapat, yoksa hiçbir şey yapma.
                $taskRef = Find-AtnTaskId $config "claude-$sessionId"
            }

            if ($taskRef) {
                $complete = @{ success = $true }
                if ($null -ne $changedFileCount) { $complete.changedFileCount = $changedFileCount }

                Add-UsageFields $complete (Get-TranscriptUsage $transcriptPath $cursor)
                Add-QuotaMetadata $complete

                Invoke-AtnOrQueue -Config $config -Method Post -Path "/api/tasks/$taskRef/complete" -Body $complete | Out-Null
            }

            Clear-PromptState $sessionId
        }

        default { }
    }
}
catch {
    # Hook, oturumu asla düşürmemeli. Teşhis için stderr'e ve günlüğe tek satır bırak.
    [Console]::Error.WriteLine("atn-hook: $($_.Exception.Message)")
    Write-AtnLog "beklenmeyen hata: $($_.Exception.Message)"
}

exit 0
