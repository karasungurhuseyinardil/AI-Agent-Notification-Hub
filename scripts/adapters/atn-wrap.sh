#!/usr/bin/env bash
# Herhangi bir komutu bir ATN görevine sarar.
#
#   atn-wrap.sh "Testleri çalıştır" -- npm test
#
# Komut başlarken görev açılır, bitince kapanır: çıkış kodu 0 ise başarılı, değilse hatalı
# ve çıktının son satırları hata mesajı olarak gider. Cursor, Windsurf ve terminalden komut
# çalıştıran her agent için yeterli olan budur — o araçların hook API'si yok, ama hepsi
# komut çalıştırıyor.
#
# Yapılandırma: ATN_URL (varsayılan http://localhost:5130) ve ATN_KEY.
# ATN_KEY yoksa komut normal çalışır, yalnızca görev açılmaz.

set -uo pipefail

TITLE="${1:-Komut}"
shift || true
[ "${1:-}" = "--" ] && shift

if [ $# -eq 0 ]; then
  echo "kullanım: atn-wrap.sh \"Başlık\" -- <komut>" >&2
  exit 2
fi

ATN_URL="${ATN_URL:-http://localhost:5130}"
ATN_KEY="${ATN_KEY:-}"
AGENT="${ATN_AGENT:-shell}"

# Değeri JSON metnine çevirir (tırnaklar dâhil).
#
# Dış araç kullanılmıyor: python3 her makinede yok ve Windows'ta adı Mağaza kısayoluna
# çözülüp sessizce boş çıktı veriyor — o durumda gövde tırnaksız kalıyor ve sunucu isteği
# reddediyordu. Bash'in kendi değişken genişletmesi her yerde aynı davranır.
json_escape() {
  local value
  value=$(printf '%s' "${1-}" | tr -d '\000-\010\013-\037')
  value=${value//\\/\\\\}
  value=${value//\"/\\\"}
  value=${value//$'\t'/\\t}
  value=${value//$'\n'/\\n}
  printf '"%s"' "$value"
}

api() {
  [ -n "$ATN_KEY" ] || return 0
  local payload
  payload=$(mktemp)
  printf '%s' "$2" > "$payload"
  curl -sS --max-time 10 -X POST "${ATN_URL}$1" \
    -H "X-Api-Key: ${ATN_KEY}" \
    -H "Content-Type: application/json; charset=utf-8" \
    --data-binary "@${payload}" 2>/dev/null
  rm -f "$payload"
}

# Git bağlamı: panelde commit ve dal bağlantısı buradan kuruluyor.
CONTEXT=""
if command -v git >/dev/null 2>&1 && git rev-parse --show-toplevel >/dev/null 2>&1; then
  ROOT=$(git rev-parse --show-toplevel)
  BRANCH=$(git rev-parse --abbrev-ref HEAD 2>/dev/null || true)
  COMMIT=$(git rev-parse HEAD 2>/dev/null || true)
  REMOTE=$(git remote get-url origin 2>/dev/null || true)

  CONTEXT=$(printf ',"project":%s' "$(json_escape "$(basename "$ROOT")")")
  [ -n "$BRANCH" ] && CONTEXT+=$(printf ',"branch":%s' "$(json_escape "$BRANCH")")
  [ -n "$COMMIT" ] && CONTEXT+=$(printf ',"commitSha":%s' "$(json_escape "$COMMIT")")
  [ -n "$REMOTE" ] && CONTEXT+=$(printf ',"metadata":{"repositoryUrl":%s}' "$(json_escape "$REMOTE")")
fi

BODY=$(printf '{"title":%s,"agentName":%s,"machineName":%s,"notify":false%s}' \
  "$(json_escape "$TITLE")" \
  "$(json_escape "$AGENT")" \
  "$(json_escape "$(hostname)")" \
  "$CONTEXT")

RESPONSE=$(api "/api/tasks" "$BODY")
TASK_ID=$(printf '%s' "$RESPONSE" | sed -n 's/.*"id"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p')

# Çıktı hem ekrana hem dosyaya: kullanıcı komutu normal çalışıyormuş gibi görmeli.
OUTPUT=$(mktemp)
trap 'rm -f "$OUTPUT"' EXIT

"$@" 2>&1 | tee "$OUTPUT"
CODE=${PIPESTATUS[0]}

if [ -n "$TASK_ID" ]; then
  if [ "$CODE" -eq 0 ]; then
    api "/api/tasks/${TASK_ID}/complete" '{"success":true}' > /dev/null
  else
    # Son satırlar hatayı anlatan kısımdır; tamamı bildirime sığmaz.
    ERROR=$(json_escape "$(tail -c 900 "$OUTPUT")")
    api "/api/tasks/${TASK_ID}/complete" \
      "$(printf '{"success":false,"errorMessage":%s}' "$ERROR")" > /dev/null
  fi
fi

exit "$CODE"
