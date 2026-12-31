#!/usr/bin/env bash
#
# AI Task Notifier komut satırı yardımcısı.
#
# Yapılandırma (öncelik sırasıyla):
#   1. ATN_URL / ATN_KEY ortam değişkenleri
#   2. ~/.atn/config  (URL=... ve KEY=... satırları)
#
# Açık görevin kimliği çalışma dizinine göre ~/.atn/state altında tutulur.
#
# Kullanım:
#   atn config <api-anahtari> [url]
#   atn start "Refactor" [--kind Refactor] [--timeout 60] [--no-git]
#   atn status tests_running ["mesaj"]
#   atn log "build başladı" [--level Warning]
#   atn done ["özet"]
#   atn fail "NullReferenceException" [--file X.cs] [--line 284]
#   atn cancel ["gerekçe"]
#   atn notify "Başlık" "Gövde"
#   atn current | show

set -euo pipefail

ATN_HOME="${HOME}/.atn"
LEVEL="Information"
KIND=""
ERROR_FILE=""
ERROR_LINE=""
TIMEOUT_MINUTES=""
USE_GIT=1

die() { printf '%s\n' "$*" >&2; exit 1; }

command -v curl >/dev/null 2>&1 || die "curl bulunamadı."

# --- Yapılandırma ---

load_config() {
  local url="${ATN_URL:-}" key="${ATN_KEY:-}"

  if [ -f "${ATN_HOME}/config" ]; then
    local name value
    while IFS='=' read -r name value; do
      case "$name" in
        \#*|'') continue ;;
      esac
      # BOM'u da temizle: dosya Windows PowerShell ile yazılmış olabilir.
      name=$(printf '%s' "$name" | sed '1s/^\xEF\xBB\xBF//' | tr -d '[:space:]' | tr '[:lower:]' '[:upper:]')
      value=$(printf '%s' "$value" | sed 's/^[[:space:]]*//; s/[[:space:]]*$//')
      [ "$name" = "URL" ] && [ -z "$url" ] && url="$value"
      [ "$name" = "KEY" ] && [ -z "$key" ] && key="$value"
    done < "${ATN_HOME}/config"
  fi

  ATN_BASE="${url:-http://localhost:5130}"
  ATN_BASE="${ATN_BASE%/}"
  ATN_TOKEN="$key"

  [ -n "$ATN_TOKEN" ] || die "API anahtarı yok. 'atn config <anahtar>' çalıştırın veya ATN_KEY set edin."
}

# request <METHOD> <PATH> [JSON]
#
# Gövde argüman olarak değil dosyadan gönderilir. Git Bash altında komut satırı
# argümanları Windows kod sayfasına çevrilir; "ı", "ş", "ğ" gibi karakterler bozulur ve
# sunucu "invalid UTF-8" diyerek 400 döner. Dosya yazımı baytları olduğu gibi korur.
request() {
  local method="$1" path="$2" body="${3:-}" response status
  local tmp; tmp=$(mktemp)
  local payload=""

  if [ -n "$body" ]; then
    payload=$(mktemp)
    printf '%s' "$body" > "$payload"

    status=$(curl -sS -o "$tmp" -w '%{http_code}' -X "$method" "${ATN_BASE}${path}" \
      -H "X-Api-Key: ${ATN_TOKEN}" -H 'Content-Type: application/json; charset=utf-8' \
      --data-binary "@${payload}")
  else
    status=$(curl -sS -o "$tmp" -w '%{http_code}' -X "$method" "${ATN_BASE}${path}" \
      -H "X-Api-Key: ${ATN_TOKEN}")
  fi

  response=$(cat "$tmp"); rm -f "$tmp"
  [ -n "$payload" ] && rm -f "$payload"

  if [ "$status" -ge 400 ]; then
    die "API hatası (HTTP ${status}): ${response}"
  fi

  printf '%s' "$response"
}

# JSON'dan tek bir alanı çeker. jq varsa onu kullanır, yoksa sed ile idare eder;
# amaç, kurulum adımı olmadan her makinede çalışmak.
json_field() {
  local json="$1" field="$2"

  if command -v jq >/dev/null 2>&1; then
    printf '%s' "$json" | jq -r ".${field} // empty"
    return
  fi

  printf '%s' "$json" | sed -n "s/.*\"${field}\"[[:space:]]*:[[:space:]]*\"\{0,1\}\([^\",}]*\)\"\{0,1\}.*/\1/p" | head -1
}

json_escape() {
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

# --- Açık görev kimliği ---

state_path() {
  mkdir -p "${ATN_HOME}/state"
  local hash
  hash=$(printf '%s' "$PWD" | sha256sum 2>/dev/null | cut -c1-16) \
    || hash=$(printf '%s' "$PWD" | shasum -a 256 | cut -c1-16)
  printf '%s/state/%s.id' "$ATN_HOME" "$hash"
}

# Dikkat: die() bir komut ikamesi ($(...)) içinde çağrılırsa yalnızca alt kabuğu
# sonlandırır, ana script akmaya devam eder. Bu yüzden çağıranlar sonucu önce
# ayrı bir değişkene almalı: `local id; id=$(current_task)`.
current_task() {
  local path; path=$(state_path)
  [ -f "$path" ] || die "Bu klasörde açık görev yok. Önce 'atn start <başlık>' çalıştırın."
  tr -d '[:space:]' < "$path"
}

# --- Git bağlamı ---

git_json_fields() {
  [ "$USE_GIT" -eq 1 ] || return 0
  command -v git >/dev/null 2>&1 || return 0

  local root branch commit
  root=$(git rev-parse --show-toplevel 2>/dev/null) || return 0
  branch=$(git rev-parse --abbrev-ref HEAD 2>/dev/null || true)
  commit=$(git rev-parse HEAD 2>/dev/null || true)

  printf ',"project":%s' "$(json_escape "$(basename "$root")")"
  [ -n "$branch" ] && printf ',"branch":%s' "$(json_escape "$branch")"
  [ -n "$commit" ] && printf ',"commitSha":%s' "$(json_escape "$commit")"
  return 0
}

changed_file_count() {
  [ "$USE_GIT" -eq 1 ] || return 0
  command -v git >/dev/null 2>&1 || return 0
  git rev-parse --show-toplevel >/dev/null 2>&1 || return 0

  git status --porcelain 2>/dev/null | grep -c '' || true
}

# --- Argüman ayrıştırma ---

COMMAND="${1:-}"
[ -n "$COMMAND" ] || die "Kullanım: atn <start|status|log|done|fail|cancel|notify|current|show|config> ..."
shift || true

POSITIONAL=()
while [ $# -gt 0 ]; do
  case "$1" in
    --kind)    KIND="$2"; shift 2 ;;
    --level)   LEVEL="$2"; shift 2 ;;
    --file)    ERROR_FILE="$2"; shift 2 ;;
    --line)    ERROR_LINE="$2"; shift 2 ;;
    --timeout) TIMEOUT_MINUTES="$2"; shift 2 ;;
    --no-git)  USE_GIT=0; shift ;;
    *)         POSITIONAL+=("$1"); shift ;;
  esac
done

# --- Komutlar ---

cmd_config() {
  [ "${#POSITIONAL[@]}" -ge 1 ] || die "Kullanım: atn config <api-anahtari> [url]"
  mkdir -p "$ATN_HOME"
  {
    printf 'URL=%s\n' "${POSITIONAL[1]:-http://localhost:5130}"
    printf 'KEY=%s\n' "${POSITIONAL[0]}"
  } > "${ATN_HOME}/config"
  chmod 600 "${ATN_HOME}/config"
  printf 'Yapılandırma kaydedildi: %s\n' "${ATN_HOME}/config"
}

cmd_start() {
  local title="${POSITIONAL[*]:-}"
  [ -n "$title" ] || die 'Başlık zorunlu: atn start "Refactor"'

  local body
  body=$(printf '{"title":%s,"machineName":%s,"agentName":"atn-cli"' \
    "$(json_escape "$title")" "$(json_escape "$(hostname)")")
  body+=$(git_json_fields)
  [ -n "$KIND" ] && body+=$(printf ',"kind":%s' "$(json_escape "$KIND")")
  [ -n "$TIMEOUT_MINUTES" ] && body+=$(printf ',"timeoutMinutes":%s' "$TIMEOUT_MINUTES")
  body+='}'

  local response id
  response=$(request POST /api/tasks "$body")
  id=$(json_field "$response" id)
  [ -n "$id" ] || die "Görev kimliği okunamadı: $response"

  printf '%s' "$id" > "$(state_path)"
  printf '▶ %s  [%s]\n' "$title" "$id"
}

cmd_status() {
  [ "${#POSITIONAL[@]}" -ge 1 ] || die "Durum zorunlu: atn status tests_running"

  local task_id; task_id=$(current_task)
  local body message
  body=$(printf '{"status":%s' "$(json_escape "${POSITIONAL[0]}")")

  if [ "${#POSITIONAL[@]}" -gt 1 ]; then
    message="${POSITIONAL[*]:1}"
    body+=$(printf ',"message":%s' "$(json_escape "$message")")
  fi

  body+='}'

  local response
  response=$(request POST "/api/tasks/${task_id}/status" "$body")
  printf '→ %s\n' "$(json_field "$response" status)"
}

cmd_log() {
  local message="${POSITIONAL[*]:-}"
  [ -n "$message" ] || die 'Mesaj zorunlu: atn log "build başladı"'

  local task_id; task_id=$(current_task)

  request POST "/api/tasks/${task_id}/logs" \
    "$(printf '{"message":%s,"level":%s,"source":"atn-cli"}' \
      "$(json_escape "$message")" "$(json_escape "$LEVEL")")" > /dev/null

  printf '· %s\n' "$message"
}

cmd_complete() {
  local success="$1" text="${POSITIONAL[*]:-}" body changed
  local task_id; task_id=$(current_task)

  body=$(printf '{"success":%s' "$success")

  if [ "$success" = "true" ]; then
    [ -n "$text" ] && body+=$(printf ',"summary":%s' "$(json_escape "$text")")
  else
    body+=$(printf ',"errorMessage":%s' "$(json_escape "${text:-Görev başarısız oldu.}")")
    [ -n "$ERROR_FILE" ] && body+=$(printf ',"errorFile":%s' "$(json_escape "$ERROR_FILE")")
    [ -n "$ERROR_LINE" ] && body+=$(printf ',"errorLine":%s' "$ERROR_LINE")
  fi

  changed=$(changed_file_count)
  [ -n "$changed" ] && body+=$(printf ',"changedFileCount":%s' "$changed")
  body+='}'

  local response
  response=$(request POST "/api/tasks/${task_id}/complete" "$body")
  rm -f "$(state_path)"

  if [ "$success" = "true" ]; then
    printf '🟢 %s\n' "$(json_field "$response" status)"
  else
    printf '🔴 %s\n' "$(json_field "$response" status)"
  fi
}

cmd_cancel() {
  local reason="${POSITIONAL[*]:-}" body='{}'
  local task_id; task_id=$(current_task)
  [ -n "$reason" ] && body=$(printf '{"reason":%s}' "$(json_escape "$reason")")

  request POST "/api/tasks/${task_id}/cancel" "$body" > /dev/null
  rm -f "$(state_path)"
  printf '⚫ iptal edildi\n'
}

cmd_notify() {
  [ "${#POSITIONAL[@]}" -ge 1 ] || die 'Kullanım: atn notify "Başlık" "Gövde"'

  local title="${POSITIONAL[0]}" body_text="${POSITIONAL[*]:1}"
  [ -n "$body_text" ] || body_text="$title"

  request POST /api/notifications \
    "$(printf '{"title":%s,"body":%s}' "$(json_escape "$title")" "$(json_escape "$body_text")")" > /dev/null

  printf '🔔 gönderildi\n'
}

case "$COMMAND" in
  config)  cmd_config ;;                        # yapılandırma anahtar gerektirmez
  start)   load_config; cmd_start ;;
  status)  load_config; cmd_status ;;
  log)     load_config; cmd_log ;;
  done)    load_config; cmd_complete true ;;
  fail)    load_config; cmd_complete false ;;
  cancel)  load_config; cmd_cancel ;;
  notify)  load_config; cmd_notify ;;
  current) current_task; printf '\n' ;;
  show)    load_config; TASK_ID=$(current_task); request GET "/api/tasks/${TASK_ID}"; printf '\n' ;;
  *)       die "Bilinmeyen komut: $COMMAND" ;;
esac
