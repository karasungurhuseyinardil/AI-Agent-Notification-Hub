#!/usr/bin/env bash
#
# Claude Code hook köprüsü — oturumu AI Task Notifier görevine bağlar.
#
# Hook olayını stdin'den JSON olarak okur ve API'ye yansıtır. İki izleme kipi vardır;
# hangisinin çalışacağını settings.json'da hangi olayları kaydettiğiniz belirler.
#
#   Prompt kipi (UserPromptSubmit kayıtlıysa)
#     Her istem kendi görevini açar, başlık istemin kendisidir. Açık görevin kimliği
#     ~/.atn/state altında oturum başına tutulur; Notification ve Stop bu göreve işler.
#
#   Oturum kipi (yalnızca SessionStart kayıtlıysa)
#     Oturum başına tek görev. Durum dosyası gerekmez: görev, oturum kimliğinden
#     türeyen externalId ile açılır ve API idempotent olduğu için her olay aynı POST'u
#     atıp mevcut görevi geri alabilir.
#
#   UserPromptSubmit  istem için yeni görev açar (prompt kipi)
#   SessionStart      oturum görevi açar (oturum kipi)
#   Notification      görevi Waiting yapar ve BİLDİRİM GÖNDERİR (Claude sizi bekliyor)
#   Stop              görevi başarıyla kapatır ve bildirim gönderir
#   SessionEnd        görev hâlâ açıksa kapatır
#
# API kapalıyken olay kaybolmaz: istek ~/.atn/queue altına yazılır ve API'ye ulaşılan ilk
# olayda sırayla tekrar oynatılır. Görevler externalId ile idempotent açıldığı için tekrar
# oynatma kopya görev üretmez.
#
# Hook hiçbir koşulda oturumu bozmaz: hatalar yutulur, çıkış kodu her zaman 0.

ATN_HOME="${HOME}/.atn"
ATN_QUEUE="${ATN_HOME}/queue"
ATN_LOG="${ATN_HOME}/hook.log"

# Kuyruk sınırsız büyümesin: API günlerce kapalı kalsa bile disk şişmesin.
ATN_QUEUE_MAX=200

finish() { exit 0; }
trap finish ERR

load_config() {
  local url="${ATN_URL:-}" key="${ATN_KEY:-}" quota="${ATN_QUOTA:-}" name value

  if [ -f "${ATN_HOME}/config" ]; then
    while IFS='=' read -r name value; do
      case "$name" in \#*|'') continue ;; esac
      name=$(printf '%s' "$name" | sed '1s/^\xEF\xBB\xBF//' | tr -d '[:space:]' | tr '[:lower:]' '[:upper:]')
      value=$(printf '%s' "$value" | sed 's/^[[:space:]]*//; s/[[:space:]]*$//')
      [ "$name" = "URL" ] && [ -z "$url" ] && url="$value"
      [ "$name" = "KEY" ] && [ -z "$key" ] && key="$value"
      [ "$name" = "QUOTA" ] && [ -z "$quota" ] && quota="$value"
    done < "${ATN_HOME}/config"
  fi

  ATN_BASE="${url:-http://localhost:5130}"; ATN_BASE="${ATN_BASE%/}"
  ATN_TOKEN="$key"
  ATN_QUOTA_ENABLED="$quota"
  [ -n "$ATN_TOKEN" ] || finish   # yapılandırılmamış: sessizce çekil

  # Uzak sunucuda zaman aşımı çok daha uzun olmalı. Ücretsiz barındırma katmanları
  # hareketsiz kalan uygulamayı uyutur; uyanış tek seferlik ama yarım dakikayı bulabilir.
  # Yerelde 10 saniye fazlasıyla yeterli, uzun beklemek hook'u kilitler.
  if [ -n "${ATN_TIMEOUT_SEC:-}" ]; then
    ATN_TIMEOUT="$ATN_TIMEOUT_SEC"
  else
    case "$ATN_BASE" in
      http://localhost*|http://127.0.0.1*|http://[::1]*|https://localhost*) ATN_TIMEOUT=10 ;;
      *) ATN_TIMEOUT=60 ;;
    esac
  fi
}

log() {
  mkdir -p "$ATN_HOME" 2>/dev/null || return 0
  if [ -f "$ATN_LOG" ] && [ "$(wc -c < "$ATN_LOG" 2>/dev/null || echo 0)" -gt 65536 ]; then
    tail -n 100 "$ATN_LOG" > "${ATN_LOG}.tmp" 2>/dev/null && mv -f "${ATN_LOG}.tmp" "$ATN_LOG"
  fi
  printf '%s %s\n' "$(date -Iseconds)" "$1" >> "$ATN_LOG" 2>/dev/null || true
}

# Gövde argüman olarak değil dosyadan gönderilir: Git Bash altında argümanlar Windows
# kod sayfasına çevrilir ve Türkçe karakterler bozulduğu için sunucu 400 döner.
#
# ATN_RESPONSE gövdeyi, ATN_HTTP durum kodunu taşır. Dönüş değeri curl'ün çıkış kodudur:
# sıfırdan farklıysa API'ye hiç ulaşılamamıştır (7 bağlantı reddedildi, 28 zaman aşımı).
# Bu ayrım kritik: ulaşılamayan istek kuyrukta beklemeli, 400/404 gibi kalıcı hatalar
# ise düşmelidir.
post_call() {
  local payload out rc
  payload=$(mktemp); out=$(mktemp)
  printf '%s' "$2" > "$payload"

  ATN_HTTP=$(curl -sS --max-time "$ATN_TIMEOUT" -o "$out" -w '%{http_code}' -X POST "${ATN_BASE}$1" \
    -H "X-Api-Key: ${ATN_TOKEN}" \
    -H 'Content-Type: application/json; charset=utf-8' \
    --data-binary "@${payload}" 2>/dev/null)
  rc=$?

  ATN_RESPONSE=$(cat "$out")
  rm -f "$payload" "$out"
  return $rc
}

# externalId'den canlı kimlik arar.
#   çıkış 0 -> API yanıt verdi; kimlik stdout'ta, görev yoksa stdout boş
#   çıkış 1 -> API'ye ulaşılamadı, karar verilemez
find_task_id() {
  local out body rc
  out=$(mktemp)

  ATN_HTTP=$(curl -sS --max-time "$ATN_TIMEOUT" -o "$out" -w '%{http_code}' -G "${ATN_BASE}/api/tasks" \
    --data-urlencode "externalId=$1" --data-urlencode 'pageSize=1' \
    -H "X-Api-Key: ${ATN_TOKEN}" 2>/dev/null)
  rc=$?

  body=$(cat "$out"); rm -f "$out"
  [ $rc -eq 0 ] || return 1
  case "$ATN_HTTP" in 2*) ;; *) return 1 ;; esac

  if command -v jq >/dev/null 2>&1; then
    printf '%s' "$body" | jq -r '.items[0].id // empty'
  else
    printf '%s' "$body" | sed -n 's/.*"id"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' | head -1
  fi

  return 0
}

# Kuyruk kaydı: ilk satır yol, kalanı gövde. Dosya adı sıralamayı taşır.
enqueue() {
  mkdir -p "$ATN_QUEUE" 2>/dev/null || return 0
  printf '%s\n%s' "$1" "$2" > "${ATN_QUEUE}/$(date +%s%N).req"

  local files count
  files=$(ls "$ATN_QUEUE"/*.req 2>/dev/null | sort)
  count=$(printf '%s\n' "$files" | grep -c '[^[:space:]]' || true)
  if [ "$count" -gt "$ATN_QUEUE_MAX" ]; then
    printf '%s\n' "$files" | head -n "$((count - ATN_QUEUE_MAX))" | xargs -r rm -f
  fi
}

# İsteği dener; API'ye ulaşılamıyorsa kuyruğa alır. Başarılı yanıt ATN_RESPONSE'ta kalır,
# aksi halde boşaltılır.
post_or_queue() {
  if ! post_call "$1" "$2"; then
    enqueue "$1" "$2"
    log "kuyruga alindi: $1"
    ATN_RESPONSE=""
    return 0
  fi

  case "$ATN_HTTP" in
    2*) ;;
    *) log "kalici hata ($ATN_HTTP): $1"; ATN_RESPONSE="" ;;
  esac

  return 0
}

# Kuyruktaki istek, kimliği henüz bilinmeyen bir göreve gidiyor olabilir; yol
# '{{ext:<externalId>}}' işaretçisi taşır ve aynı kuyrukta daha önce gelen oluşturma
# isteğinin yanıtından çözülür. Oluşturma isteği önceki bir turda gönderilmişse yanıtı
# artık elde yoktur; o zaman API'ye sorulur, yoksa görev sonsuza dek açık kalırdı.
#   çıkış 0 -> çözüldü, 1 -> görev yok (düşürülebilir), 2 -> API yanıt vermedi (beklemeli)
resolve_queue_path() {
  local path="$1" map="$2" key id
  case "$path" in
    *'{{ext:'*) ;;
    *) printf '%s' "$path"; return 0 ;;
  esac

  key=${path#*\{\{ext:}; key=${key%%\}\}*}
  id=$(grep -m1 -F "${key}	" "$map" 2>/dev/null | cut -f2)
  if [ -z "$id" ]; then
    id=$(find_task_id "$key") || return 2
  fi
  [ -n "$id" ] || return 1

  printf '%s' "${path%%\{\{ext:*}${id}${path#*\}\}}"
}

# Kuyruğu sırayla oynatır. İlk "ulaşılamıyor" hatasında durur: sıra korunmalı, yoksa
# görev kapatma isteği kendisinden önceki oluşturma isteğinden önce gidebilir.
sync_queue() {
  [ -d "$ATN_QUEUE" ] || return 0

  local map file path body resolved id rc sent=0
  map=$(mktemp)

  for file in $(ls "$ATN_QUEUE"/*.req 2>/dev/null | sort); do
    path=$(head -1 "$file")
    body=$(tail -n +2 "$file")

    rc=0
    resolved=$(resolve_queue_path "$path" "$map") || rc=$?

    if [ "$rc" -eq 2 ]; then
      log "kuyruk bekliyor: gorev kimligi sorulamadi"
      rm -f "$map"
      return 0
    fi

    if [ "$rc" -ne 0 ]; then
      log "kuyruk kaydi cozulemedi, dusuruldu: $path"
      rm -f "$file"
      continue
    fi

    if ! post_call "$resolved" "$body"; then
      log "kuyruk bekliyor: API kapali"
      rm -f "$map"
      return 0
    fi

    case "$ATN_HTTP" in
      2*)
        # Oluşturma isteğinin yanıtı, sonraki kayıtların işaretçisini çözer.
        id=$(field "$ATN_RESPONSE" id)
        if [ -n "$id" ]; then
          printf '%s\t%s\n' "$(field "$body" externalId)" "$id" >> "$map"
        fi
        sent=$((sent + 1))
        ;;
      *) log "kuyruk kaydi kalici hata aldi ($ATN_HTTP), dusuruldu: $resolved" ;;
    esac

    rm -f "$file"
  done

  rm -f "$map"
  [ "$sent" -gt 0 ] && log "kuyruktan $sent kayit gonderildi"
  return 0
}

# Çalışan bir Python bulur. Varlığı yetmez, sınanır: Windows'ta `python3` çoğu kez Microsoft
# Store kısayoludur — PATH'te görünür ama çalışmaz; gerçek yorumlayıcı `python` adıyla durur.
find_python() {
  local candidate
  for candidate in python3 python; do
    if "$candidate" -c '' >/dev/null 2>&1; then printf '%s' "$candidate"; return 0; fi
  done
  return 0
}

ATN_PYTHON=""
command -v jq >/dev/null 2>&1 || ATN_PYTHON=$(find_python)

# JSON'un üst düzey alanını okur. sed yalnızca son çaredir: tırnak ya da virgül içeren
# istemi ilk virgülde keser.
field() {
  if command -v jq >/dev/null 2>&1; then
    printf '%s' "$1" | jq -r ".${2} // empty"
  elif [ -n "$ATN_PYTHON" ]; then
    printf '%s' "$1" | "$ATN_PYTHON" -c '
import json, sys
try:
    value = json.loads(sys.stdin.buffer.read().decode("utf-8")).get(sys.argv[1])
except (ValueError, AttributeError):
    value = None
if value is not None and value is not False:
    text = value if isinstance(value, str) else json.dumps(value)
    sys.stdout.buffer.write(text.encode("utf-8", "replace"))
' "$2"
  else
    printf '%s' "$1" | sed -n "s/.*\"${2}\"[[:space:]]*:[[:space:]]*\"\{0,1\}\([^\",}]*\)\"\{0,1\}.*/\1/p" | head -1
  fi
}

escape() {
  local value
  # Dış yorumlayıcı kullanılmıyor: Windows'ta `python3` çoğu kez çalışmayan Mağaza
  # kısayoludur; o durumda satır sonları kaçırılmadan kalıyor ve sunucu gövdeyi reddediyordu.
  value=$(printf '%s' "${1-}" | tr -d '\000-\010\013-\037')
  value=${value//\\/\\\\}
  value=${value//\"/\\\"}
  value=${value//$'\t'/\\t}
  value=${value//$'\n'/\\n}
  printf '"%s"' "$value"
}

command -v curl >/dev/null 2>&1 || finish

PAYLOAD=$(cat)
[ -n "$PAYLOAD" ] || finish

load_config

EVENT=$(field "$PAYLOAD" hook_event_name)
SESSION=$(field "$PAYLOAD" session_id)
WORKDIR=$(field "$PAYLOAD" cwd)
TRANSCRIPT=$(field "$PAYLOAD" transcript_path)
[ -n "$SESSION" ] || finish

PROJECT=""; BRANCH=""; COMMIT=""; CHANGED=""; REMOTE=""; PR_NUMBER=""

if [ -n "$WORKDIR" ] && [ -d "$WORKDIR" ] && command -v git >/dev/null 2>&1; then
  ROOT=$(cd "$WORKDIR" && git rev-parse --show-toplevel 2>/dev/null || true)
  if [ -n "$ROOT" ]; then
    PROJECT=$(basename "$ROOT")
    BRANCH=$(cd "$WORKDIR" && git rev-parse --abbrev-ref HEAD 2>/dev/null || true)
    COMMIT=$(cd "$WORKDIR" && git rev-parse HEAD 2>/dev/null || true)
    CHANGED=$(cd "$WORKDIR" && git status --porcelain 2>/dev/null | grep -c '' || true)

    # Uzak adres panelde commit ve dal bağlantısına çevrilir; ham hâliyle gönderiliyor
    # (SSH ya da HTTPS), tarayıcı adresine sunucu çeviriyor.
    REMOTE=$(cd "$WORKDIR" && git remote get-url origin 2>/dev/null || true)

    # gh CLI kuruluysa dalın açık PR numarası; yoksa alan hiç gönderilmez.
    if command -v gh >/dev/null 2>&1; then
      PR_NUMBER=$(cd "$WORKDIR" && gh pr view --json number --jq .number 2>/dev/null || true)
      case "$PR_NUMBER" in (*[!0-9]*|"") PR_NUMBER="" ;; esac
    fi
  fi
fi

# Prompt kipinde açık görevin kimliği oturum başına bir dosyada tutulur; Notification ve
# Stop olayları "hangi görev" sorusunu buradan yanıtlar.
#
# Dosya "<taskId>\t<externalId>" tutar: API kapalıyken görev oluşturulamadığı için kimlik
# henüz yoktur, ama externalId zaten bellidir ve sonraki istekler ona işaretçiyle bağlanır.
STATE_FILE="${ATN_HOME}/state/claude-$(printf '%s' "$SESSION" | tr -c 'A-Za-z0-9._-' '_').task"
BACKGROUND_MARKER="${STATE_FILE%.task}.background"

# Üçüncü alan usageLine: bu göreve kadar sayılmış transcript satırı. Bir sonraki görev
# oradan devam eder, aynı tüketim iki göreve yazılmaz.
write_state() {
  mkdir -p "${ATN_HOME}/state"
  printf '%s\t%s\t%s' "$1" "$2" "${3:-0}" > "$STATE_FILE"
}

# Eski kurulumlarda üçüncü alan yoktur; o durumda baştan sayılır.
state_usage_line() {
  local value
  [ -s "$STATE_FILE" ] || { printf '0'; return 0; }
  value=$(cut -f3 -s < "$STATE_FILE")
  case "$value" in
    ''|*[!0-9]*) printf '0' ;;
    *) printf '%s' "$value" ;;
  esac
}

# Görevi yol içinde nasıl adresleyeceğimiz: kimlik varsa kimlik, yoksa kuyrukta çözülecek
# işaretçi. Eski kurulumlar dosyaya düz kimlik yazıyordu; o biçim de okunur.
#
# Kritik durum: görev API kapalıyken kuyruğa alındıysa dosyada kimlik yoktur. Kuyruk bu
# arada boşalmış (görev gerçekten oluşmuş) olabilir; işaretçiyi düz metin olarak
# göndermek 404 verir ve görev sonsuza dek açık kalır. O yüzden önce canlı arama yapılır
# ve durum dosyası gerçek kimlikle tamir edilir.
state_task_ref() {
  [ -s "$STATE_FILE" ] || return 0

  local raw id ext resolved
  raw=$(cat "$STATE_FILE")
  id=$(printf '%s' "$raw" | cut -f1)
  ext=$(printf '%s' "$raw" | cut -f2 -s)

  if [ -n "$id" ]; then printf '%s' "$id"; return 0; fi
  [ -n "$ext" ] || return 0

  if resolved=$(find_task_id "$ext"); then
    if [ -n "$resolved" ]; then
      write_state "$resolved" "$ext" "$(state_usage_line)"
      printf '%s' "$resolved"
    else
      # API yanıt verdi ama görev yok: adreslenecek bir şey kalmamış.
      log "durum dosyasindaki gorev bulunamadi, birakildi: $ext"
      rm -f "$STATE_FILE"
    fi
  else
    # API'ye ulaşılamadı: istek kuyruğa düşsün, işaretçi orada çözülür.
    printf '{{ext:%s}}' "$ext"
  fi
}

# Claude Code oturum kaydından (transcript, JSONL) token tüketimini toplar.
#
# Neden satır imleci ($2): prompt kipinde her istem ayrı bir görevdir ama transcript
# oturum boyunca tek dosyadır; imleç olmadan her görev baştan sayar ve toplam şişer.
#
# Neden message.id ile tekilleştirme: aynı yanıt transcript'e birden çok satır olarak
# yazılabiliyor (ölçülen bir oturumda 129 usage satırına karşılık 73 benzersiz yanıt).
#
# Çıktı: "<input> <output> <cacheCreation> <cacheRead> <lineCount> <model>".
# jq da python3 da yoksa token okunamaz; sayaçlar sıfır döner ve alanlar hiç
# gönderilmez — yanlış sayı göndermektense hiç göndermemek yeğdir.
transcript_usage() {
  local path="$1" from="${2:-0}" total

  # Dosya yoksa önce bunu ele: yönlendirme kabuk düzeyinde hata basar, `2>/dev/null`
  # komuta uygulandığı için o satırı bastıramaz ve hook stderr'e çöp bırakır.
  [ -f "$path" ] || { printf '0 0 0 0 0 '; return 0; }

  total=$(wc -l < "$path" 2>/dev/null | tr -d ' ')
  [ -n "$total" ] || total=0

  if command -v jq >/dev/null 2>&1; then
    tail -n "+$((from + 1))" "$path" 2>/dev/null | jq -rs --argjson total "$total" '
      [ .[] | select(.message?.usage?) ]
      | unique_by(.message.id // (.|tostring))
      | { i: (map(.message.usage.input_tokens // 0) | add // 0),
          o: (map(.message.usage.output_tokens // 0) | add // 0),
          cc: (map(.message.usage.cache_creation_input_tokens // 0) | add // 0),
          cr: (map(.message.usage.cache_read_input_tokens // 0) | add // 0),
          m: (map(.message.model // empty) | last // "") }
      | "\(.i) \(.o) \(.cc) \(.cr) \($total) \(.m)"' 2>/dev/null && return 0
  fi

  local python="${ATN_PYTHON:-$(find_python)}"

  if [ -n "$python" ]; then
    "$python" - "$path" "$from" <<'PY' 2>/dev/null && return 0
import json, sys

path, start = sys.argv[1], int(sys.argv[2])
seen, totals, model, lines = set(), [0, 0, 0, 0], "", 0

with open(path, encoding="utf-8", errors="replace") as handle:
    for index, line in enumerate(handle):
        lines = index + 1
        if index < start:
            continue
        try:
            entry = json.loads(line)
        except ValueError:
            continue
        message = entry.get("message")
        if not isinstance(message, dict):
            continue
        usage = message.get("usage")
        if not isinstance(usage, dict):
            continue
        identifier = message.get("id")
        if identifier:
            if identifier in seen:
                continue
            seen.add(identifier)
        totals[0] += usage.get("input_tokens") or 0
        totals[1] += usage.get("output_tokens") or 0
        totals[2] += usage.get("cache_creation_input_tokens") or 0
        totals[3] += usage.get("cache_read_input_tokens") or 0
        model = message.get("model") or model

print("%d %d %d %d %d %s" % (totals[0], totals[1], totals[2], totals[3], lines, model))
PY
  fi

  printf '0 0 0 0 %s ' "$total"
}

# transcript_usage çıktısını genel değişkenlere açar.
read_usage() {
  USAGE_IN=0; USAGE_OUT=0; USAGE_CC=0; USAGE_CR=0; USAGE_LINES=0; USAGE_MODEL=""
  TRANSCRIPT=$(resolve_transcript_path "$TRANSCRIPT" "$SESSION")
  [ -n "$TRANSCRIPT" ] || return 0
  read -r USAGE_IN USAGE_OUT USAGE_CC USAGE_CR USAGE_LINES USAGE_MODEL <<EOF
$(transcript_usage "$TRANSCRIPT" "${1:-0}")
EOF
}

# Token alanlarını JSON gövdesine ekler. Hepsi sıfırsa hiçbir alan eklenmez: backend
# null gelen alanı "dokunma" sayar, sıfır göndermek mevcut değeri ezerdi.
usage_fields() {
  [ $((USAGE_IN + USAGE_OUT + USAGE_CC + USAGE_CR)) -gt 0 ] || return 0
  printf ',"inputTokens":%s,"outputTokens":%s,"cacheCreationTokens":%s,"cacheReadTokens":%s' \
    "$USAGE_IN" "$USAGE_OUT" "$USAGE_CC" "$USAGE_CR"
}

resolve_transcript_path() {
  local path="$1" session="$2" found drive rest
  if [ -n "$path" ]; then
    case "$path" in
      /[a-zA-Z]/*)
        drive=$(printf '%s' "$path" | cut -d/ -f2)
        rest=$(printf '%s' "$path" | cut -d/ -f3-)
        path="${drive}:/${rest}"
        ;;
    esac
    if [ -f "$path" ]; then printf '%s' "$path"; return 0; fi
  fi

  [ -n "$session" ] || return 0
  found=$(find "${HOME}/.claude" -name "${session}.jsonl" 2>/dev/null | head -1)
  [ -n "$found" ] && printf '%s' "$found"
}

# Claude aboneliğinin doluluk oranı. Varsayılan KAPALI: Claude Code'un oturum belirtecini
# okuyup Anthropic'in belgelenmemiş bir uç noktasına gönderir. Kullanıcı bunu bilerek açmalı
# (~/.atn/config içinde QUOTA=1 ya da ATN_QUOTA=1). Belirteç ATN sunucusuna hiç gitmez.
get_anthropic_quota() {
  QUOTA_FIELDS=""
  [ "${ATN_QUOTA_ENABLED:-}" = "1" ] || return 0

  local cred_file="${HOME}/.claude/.credentials.json" res token session_percent session_resets weekly_percent weekly_resets
  [ -f "$cred_file" ] || return 0

  if command -v jq >/dev/null 2>&1; then
    token=$(jq -r '.claudeAiOauth.accessToken // .claudeAiOauth.token // empty' "$cred_file" 2>/dev/null)
  else
    token=$(sed -n 's/.*"accessToken"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$cred_file" | head -1)
  fi

  [ -n "$token" ] || return 0

  res=$(curl -sS --max-time 5 -H "Authorization: Bearer $token" \
    -H "User-Agent: AiTaskNotifier/1.0" \
    -H "Accept: application/json" \
    -H "anthropic-beta: oauth-2025-04-20" \
    "https://api.anthropic.com/api/oauth/usage" 2>/dev/null)

  [ -n "$res" ] || return 0

  QUOTA_FIELDS=""
  if command -v jq >/dev/null 2>&1; then
    session_percent=$(printf '%s' "$res" | jq -r '.five_hour.utilization // empty' 2>/dev/null | awk '{print int($1+0.5)}')
    session_resets=$(printf '%s' "$res" | jq -r '.five_hour.resets_at // empty' 2>/dev/null)
    weekly_percent=$(printf '%s' "$res" | jq -r '.seven_day.utilization // empty' 2>/dev/null | awk '{print int($1+0.5)}')
    weekly_resets=$(printf '%s' "$res" | jq -r '.seven_day.resets_at // empty' 2>/dev/null)

    [ -n "$session_percent" ] && QUOTA_FIELDS+=$(printf '"sessionLimitPercent":%s,' "$(escape "$session_percent")")
    [ -n "$session_resets" ] && QUOTA_FIELDS+=$(printf '"sessionResetsAt":%s,' "$(escape "$session_resets")")
    [ -n "$weekly_percent" ] && QUOTA_FIELDS+=$(printf '"weeklyLimitPercent":%s,' "$(escape "$weekly_percent")")
    [ -n "$weekly_resets" ] && QUOTA_FIELDS+=$(printf '"weeklyResetsAt":%s,' "$(escape "$weekly_resets")")
    QUOTA_FIELDS=${QUOTA_FIELDS%,}
  fi
}

# Kota ve depo bilgisi tek bir metadata nesnesinde birleşir. İki ayrı "metadata" anahtarı
# yazmak geçersiz JSON üretir; sunucu da ikincisini görüp ilkini düşürürdü.
quota_fields() {
  local fields=""

  get_anthropic_quota
  [ -n "$QUOTA_FIELDS" ] && fields="$QUOTA_FIELDS"

  if [ -n "$REMOTE" ]; then
    [ -n "$fields" ] && fields+=","
    fields+=$(printf '"repositoryUrl":%s' "$(escape "$REMOTE")")
  fi

  if [ -n "$PR_NUMBER" ]; then
    [ -n "$fields" ] && fields+=","
    fields+=$(printf '"pullRequestNumber":%s' "$(escape "$PR_NUMBER")")
  fi

  [ -n "$fields" ] || return 0
  printf ',"metadata":{%s}' "$fields"
}

# Ortak görev alanları (proje, dal, commit, makine).
context_fields() {
  [ -n "$PROJECT" ] && printf ',"project":%s' "$(escape "$PROJECT")"
  [ -n "$BRANCH" ]  && printf ',"branch":%s' "$(escape "$BRANCH")"
  [ -n "$COMMIT" ]  && printf ',"commitSha":%s' "$(escape "$COMMIT")"
  printf ',"machineName":%s' "$(escape "$(hostname)")"
}

# Oturum görevini açar ya da mevcut olanı geri alır (aynı externalId ikinci görev açmaz).
# Oturum saatlerce sürebilir; yine de sınır var: çöken oturumun görevi açık kalmasın.
TASK_TIMEOUT_MINUTES=720
session_task_id() {
  local body
  body=$(printf '{"title":%s,"externalId":%s,"agentName":"claude-code","kind":"CodeGeneration","timeoutMinutes":%s%s%s}' \
    "$(escape 'Claude Code oturumu')" "$(escape "claude-${SESSION}")" "$TASK_TIMEOUT_MINUTES" "$(context_fields)" "$(quota_fields)")
  post_or_queue /api/tasks "$body"
  field "$ATN_RESPONSE" id
}

# Önce prompt kipinin açık görevi, yoksa oturum kipine düş. API kapalıysa kimlik yerine
# kuyrukta çözülecek işaretçi döner.
resolve_task_ref() {
  local ref id
  ref=$(state_task_ref)
  if [ -n "$ref" ]; then printf '%s' "$ref"; return 0; fi

  id=$(session_task_id)
  if [ -n "$id" ]; then printf '%s' "$id"; else printf '{{ext:claude-%s}}' "$SESSION"; fi
}

# Önce birikmiş kuyruğu boşalt: API yeni ayağa kalkmışsa kaçan olaylar bu olayla birlikte
# sisteme düşsün.
sync_queue

case "$EVENT" in
  UserPromptSubmit)
    PROMPT=$(field "$PAYLOAD" prompt)

    # Claude Code, arka plandaki bir iş bitince <task-notification>, bir alt ajan yazınca
    # <agent-message from="..."> ile başlayan metni istem gibi yollar. Onu kullanıcı yazmadı:
    # görev açmaz, bildirim göndermez, açık görevi kapatmaz. Açık görev yoksa işaret
    # bırakılır; yoksa Stop bomboş bir "Claude Code oturumu" görevi açıp bildirirdi.
    if [[ "$PROMPT" =~ ^[[:space:]]*\<(task-notification\>|agent-message[[:space:]]) ]]; then
      if [ ! -s "$STATE_FILE" ]; then
        mkdir -p "${ATN_HOME}/state"
        : > "$BACKGROUND_MARKER"
      fi
      finish
    fi
    rm -f "$BACKGROUND_MARKER"

    # Görev listesi tek satır gösterir: istemi tek satıra indir ve makul bir yerden kes.
    # Adresler alan adına iner: tam URL telefon bildiriminde bağlantıya dönüşüp başlığı
    # satırlarca sarıyor, kalan karakteri de istemin asıl cümlesinden çalıyordu. İstemin
    # tamamı zaten description alanında duruyor.
    SHORT=$(printf '%s' "$PROMPT" | tr '\n\r\t' '   ' \
      | sed -E 's#https?://(www\.)?([^/ ]+)[^ ]*#\2#g; s/  */ /g; s/^ //; s/ $//')
    [ -n "$SHORT" ] || SHORT="Claude Code istemi"
    [ ${#SHORT} -gt 60 ] && SHORT="$(printf '%.57s' "$SHORT")..."

    # Önceki istemin imlecinden bu yana tüketilen token, kapanan göreve yazılır.
    read_usage "$(state_usage_line)"

    # Önceki istem hâlâ açıksa kapat: tek oturumda üst üste açık görev birikmesin.
    # Görev elle silinmiş olabilir; hata yeni istemi engellemez.
    PREVIOUS=$(state_task_ref)
    if [ -n "$PREVIOUS" ]; then
      post_or_queue "/api/tasks/${PREVIOUS}/complete" \
        "$(printf '{"success":true,"summary":"Yeni istem geldi.","notify":false%s%s}' "$(usage_fields)" "$(quota_fields)")" > /dev/null
    fi

    EXTERNAL_ID="claude-${SESSION}-$(date +%s%N)"
    MODEL_FIELD=""
    [ -n "$USAGE_MODEL" ] && MODEL_FIELD=$(printf ',"aiModel":%s' "$(escape "$USAGE_MODEL")")

    # description için maksimum 3900 karakter (validator sınırı 4000)
    PROMPT_DESC="$PROMPT"
    if [ ${#PROMPT_DESC} -gt 3900 ]; then PROMPT_DESC="$(printf '%.3900s' "$PROMPT_DESC")..."; fi

    # notify:true — madde alındı bildirimi
    BODY=$(printf '{"title":%s,"description":%s,"externalId":%s,"agentName":"claude-code","kind":"CodeGeneration","timeoutMinutes":%s,"notify":true%s%s%s}' \
      "$(escape "$SHORT")" "$(escape "$PROMPT_DESC")" \
      "$(escape "$EXTERNAL_ID")" "$TASK_TIMEOUT_MINUTES" "$(context_fields)" "$MODEL_FIELD" "$(quota_fields)")

    # API kapalıysa kimlik boş gelir ama istek kuyrukta durur: externalId'yi sakla,
    # sonraki olaylar işaretçiyle bağlansın.
    post_or_queue /api/tasks "$BODY"
    write_state "$(field "$ATN_RESPONSE" id)" "$EXTERNAL_ID" "$USAGE_LINES"
    ;;

  SessionStart)
    session_task_id > /dev/null
    ;;

  Notification)
    # Arka plan turu kullanıcıyı çağırdıysa artık sessiz değildir: Stop, burada açılan
    # görevi kapatabilsin.
    rm -f "$BACKGROUND_MARKER"

    TASK_REF=$(resolve_task_ref)
    [ -n "$TASK_REF" ] || finish
    MESSAGE=$(field "$PAYLOAD" message)
    [ -n "$MESSAGE" ] || MESSAGE="Claude girdi bekliyor."
    post_or_queue "/api/tasks/${TASK_REF}/status" \
      "$(printf '{"status":"Waiting","message":%s,"notify":true}' "$(escape "$MESSAGE")")" > /dev/null
    ;;

  StopFailure)
    # Tur API hatasıyla bitti (kota, sunucu hatası, oturum düşmesi): Stop çalışmaz.
    if [ -f "$BACKGROUND_MARKER" ]; then rm -f "$BACKGROUND_MARKER"; finish; fi

    read_usage "$(state_usage_line)"
    TASK_REF=$(resolve_task_ref)
    [ -n "$TASK_REF" ] || finish

    REASON=$(field "$PAYLOAD" error)
    DETAIL=$(field "$PAYLOAD" last_assistant_message)
    [ -n "$DETAIL" ] || DETAIL=$(field "$PAYLOAD" error_details)
    MESSAGE="Claude API hatası (${REASON:-unknown})"
    [ -n "$DETAIL" ] && MESSAGE="${MESSAGE}: ${DETAIL}"

    COMPLETE=$(printf '{"success":false,"errorMessage":%s' "$(escape "${MESSAGE:0:1000}")")
    [ -n "$CHANGED" ] && COMPLETE+=$(printf ',"changedFileCount":%s' "$CHANGED")
    COMPLETE+=$(usage_fields)
    COMPLETE+=$(quota_fields)
    COMPLETE+='}'
    post_or_queue "/api/tasks/${TASK_REF}/complete" "$COMPLETE" > /dev/null
    rm -f "$STATE_FILE"

    # Claude Code kota açılınca tura kendiliğinden devam edebilir. O turun Stop'u sessiz
    # geçmeli: yoksa boş bir görev açıp tüketimi baştan sayardı.
    mkdir -p "${ATN_HOME}/state"
    : > "$BACKGROUND_MARKER"
    ;;

  Interrupt|UserInterrupt)
    # Interrupt'ı yeni Claude Code sürümleri kendisi yollar. UserInterrupt'ı atn-watch.ps1
    # üretir: eski sürümler kesintide hiçbir hook çalıştırmıyor. İkisi birden gelirse
    # ikincisi açık görev bulamaz ve sessizce çıkar.
    if [ "$EVENT" = "Interrupt" ]; then
      log "kesinti olayi: kaynak=$(field "$PAYLOAD" source) neden=$(field "$PAYLOAD" reason) yol=$(field "$PAYLOAD" via)"
    fi

    # resolve_task_ref bilerek kullanılmıyor: açık istem görevi yoksa o çağrı bomboş bir
    # oturum görevi açar ve anında kapatırdı.
    read_usage "$(state_usage_line)"

    TASK_REF=$(state_task_ref)
    [ -n "$TASK_REF" ] || finish

    # interruptedByUser bildirimin rengini ve ilk satırını belirler; durum yine Succeeded.
    COMPLETE='{"success":true,"interruptedByUser":true,"summary":"Kullanıcı durdurdu."'
    [ -n "$CHANGED" ] && COMPLETE+=$(printf ',"changedFileCount":%s' "$CHANGED")
    COMPLETE+=$(usage_fields)
    COMPLETE+=$(quota_fields)
    COMPLETE+='}'
    post_or_queue "/api/tasks/${TASK_REF}/complete" "$COMPLETE" > /dev/null
    rm -f "$STATE_FILE"
    ;;

  Stop|SessionEnd)
    if [ -f "$BACKGROUND_MARKER" ]; then
      rm -f "$BACKGROUND_MARKER"
      [ "$EVENT" = "Stop" ] && finish
    fi

    # İmleci görev kapanmadan önce oku. Oturum kipinde imleç yoktur (0): transcript'in
    # tamamı bu tek göreve aittir, ikinci kapanışta toplam yeniden yazılır.
    read_usage "$(state_usage_line)"

    if [ "$EVENT" = "SessionEnd" ]; then
      # Kapanışta YENİ görev açılmaz. Stop az önce maddeyi kapatıp durum dosyasını
      # sildiyse resolve_task_ref burada boş bir "Claude Code oturumu" görevi açar,
      # transcript'i imleçsiz baştan sayar ve aynı tüketimi ikinci kez raporlar.
      # Oturum kipinde SessionStart'ın açtığı görev varsa o kapatılır.
      TASK_REF=$(state_task_ref)
      [ -n "$TASK_REF" ] || TASK_REF=$(find_task_id "claude-${SESSION}" || true)
    else
      TASK_REF=$(resolve_task_ref)
    fi

    if [ -z "$TASK_REF" ]; then rm -f "$STATE_FILE"; finish; fi
    # Özet bilerek boş: "Madde bitti." bildirimde durum satırının altına ikinci kez
    # "tamamlandı" yazmaktan başka bir şey yapmıyordu.
    COMPLETE='{"success":true'
    [ -n "$CHANGED" ] && COMPLETE+=$(printf ',"changedFileCount":%s' "$CHANGED")
    COMPLETE+=$(usage_fields)
    COMPLETE+=$(quota_fields)
    COMPLETE+='}'
    post_or_queue "/api/tasks/${TASK_REF}/complete" "$COMPLETE" > /dev/null
    # İstek kuyruğa düşmüş olsa bile durum dosyası silinebilir: kuyruktaki kayıt görevi
    # işaretçiyle kendi başına adresliyor.
    rm -f "$STATE_FILE"
    ;;
esac

exit 0
