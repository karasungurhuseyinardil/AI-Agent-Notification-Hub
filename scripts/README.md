# Script'ler

Üç ayrı şey var:

| Script | Ne işe yarar |
|---|---|
| `atn.ps1` / `atn.sh` | **Elle** kullandığınız CLI. `atn start` … `atn done`. |
| `claude/atn-hook.*` | Claude Code'a takılan **otomatik** köprü. Hiçbir şey yazmanıza gerek kalmaz. |
| `claude/atn-watch.ps1` | Kesinti gözcüsü — durdurma düğmesine bastığınızda görevi kapatır (bkz. [Kesintiler](#kesintiler)). |
| `build-portable.ps1` | Taşınabilir tek dosya sürümü üretir. |
| `service/*.ps1` | Backend'i ve gözcüyü Windows oturum açılışında arka planda başlatır; buluttaki PostgreSQL'i yedekler. |

İkisi de aynı yapılandırmayı okur.

---

## Kurulum

### 1. Yapılandırma

```powershell
# PowerShell
.\scripts\atn.ps1 config atn_ANAHTARINIZ http://localhost:5130
```

```bash
# bash
chmod +x scripts/atn.sh
./scripts/atn.sh config atn_ANAHTARINIZ http://localhost:5130
```

`~/.atn/config` dosyasına yazılır. Ortam değişkeni tercih ederseniz `ATN_URL` / `ATN_KEY`
her zaman dosyadan önce gelir.

**Buluta aldıysanız** adres olarak sunucunuzu verin:

```powershell
.\scripts\atn.ps1 config atn_ANAHTARINIZ https://<ad>.onrender.com
```

Uzak adres verildiğinde istek zaman aşımı kendiliğinden 10 saniyeden 60 saniyeye çıkar:
ücretsiz barındırma katmanları hareketsiz uygulamayı uyutur ve uyanış yarım dakikayı
bulabilir. Hook bunu beklemez, istekleri arka plandaki gönderici yollar. Elle ayarlamak
isterseniz `ATN_TIMEOUT_SEC`. Kurulum:
[docs/DEPLOY.md](../docs/DEPLOY.md).

### 2. PATH'e alın (isteğe bağlı, ama `atn` yazabilmek için gerekli)

PowerShell profilinize:

```powershell
function atn { & "C:\path\to\AI-Agent-Notification-Hub\scripts\atn.ps1" @args }
```

bash için `~/.bashrc`:

```bash
alias atn='"/path/to/AI-Agent-Notification-Hub/scripts/atn.sh"'
```

---

## CLI kullanımı

```bash
atn start "Refactor" --kind Refactor     # görev açar, git bağlamını kendi yakalar
atn status tests_running                 # ara durum (bildirim göndermez)
atn log "38 test çalışıyor"              # log satırı
atn done "hepsi geçti"                   # 🟢 telefona bildirim
atn fail "NullReferenceException" --file CustomerService.cs --line 284   # 🔴 bildirim
```

Diğerleri:

```bash
atn cancel "vazgeçtim"
atn notify "Dikkat" "Migration onayı bekliyor"
atn current                              # açık görevin kimliği
atn show                                 # açık görevin tam JSON'u
```

Uzun süren işlerde zaman aşımını kapatın:

```bash
atn start "Gece boyu migration" --timeout 0
```

**Açık görev nasıl hatırlanıyor?** Çalışma dizininin hash'i ile `~/.atn/state` altında.
Yani her repo/klasör kendi görevini taşır; iki projede paralel görev açabilirsiniz.

Otomatik yakalanan git bağlamı: proje adı (repo klasörü), branch, commit SHA ve
`done`/`fail` anında değişen dosya sayısı. `--no-git` ile kapatılır.

### Tipik kullanım: uzun bir komutu sarmalamak

```bash
atn start "Full build" --kind Build
if dotnet build && dotnet test; then atn done; else atn fail "build/test patladı"; fi
```

---

> Claude Code dışındaki agent'lar (Cursor, Windsurf, OpenAI, Gemini) için:
> [adapters/README.md](adapters/README.md)

## Claude Code entegrasyonu

Hook script'i Claude Code'un işini göreve bağlar. **İki kip vardır; hangisinin
çalışacağını `settings.json`'a hangi olayları yazdığınız belirler.**

| Olay | Davranış |
|---|---|
| `UserPromptSubmit` | **Her istem kendi görevini açar**, başlık istemin kendisi olur ve **bildirim gider** (prompt kipi) |
| `SessionStart` | Oturum başına tek görev açılır (oturum kipi) |
| `Notification` | Görev `Waiting` olur ve **bildirim gider** — Claude izin/girdi bekliyor |
| `Stop` | Görev başarıyla kapanır, **"Görev tamamlandı" bildirimi gider**, değişen dosya sayısı yazılır |
| `StopFailure` | Tur API hatasıyla bitti (kota, sunucu hatası): görev **hatalı** kapanır, bildirim gider |
| `Interrupt` | Yanıtı siz durdurdunuz: görev "Kullanıcı durdurdu" diye kapanır (bkz. [Kesintiler](#kesintiler)) |
| `SessionEnd` | Görev hâlâ açıksa kapatılır |

Prompt kipinde döngü şudur: madde yazarsınız → 🔵 "Görev başladı" → (gerekirse 🟡 "Görev
bekliyor") → 🟢 "Görev tamamlandı" → yeni madde. Başlangıç bildirimi düşük
öncelikliktir (sessiz); `Waiting` ve bitiş bildirimleri telefonu titretir.

Başlangıç bildirimi hiç istenmiyorsa panelden kanalın **en düşük önceliğini** `Default`
yapın: "kuyruğa alındı" satırları düşer, bekleyen ve biten görev bildirimleri kalır.
Eşik hook'un `notify` isteğini de bağlar — kanalın sahibi son sözü söyler.

En değerlisi `Notification`: Claude izin isterken siz başka odadaysanız telefonunuz titrer.

**Hangi kipi seçmeli?**

- **Prompt kipi** (`UserPromptSubmit` + `Notification` + `Stop`) — panelde her istem ayrı
  satır olur, ne istediğinizi geriye dönük görürsünüz. Daha ayrıntılı, daha çok kayıt.
- **Oturum kipi** (`SessionStart` + `Notification` + `Stop`) — oturum başına tek satır.
  Daha sessiz.

İkisini birden yazmayın: her oturumda bir de "Claude Code oturumu" görevi birikir.

Prompt kipi açık görevin kimliğini `~/.atn/state/claude-<session_id>.task` altında tutar
ve `Stop` anında siler. Aynı oturumda yeni istem gelirse önceki görev **sessizce**
(bildirim göndermeden) kapatılır, böylece üst üste açık görev birikmez.

Oturum kipi durum dosyası tutmaz: görev `externalId = claude-<session_id>` ile açılır ve
API idempotent olduğu için her hook aynı POST'u atıp mevcut görevi geri alır.

### Kurulum

`~/.claude/settings.json` (veya proje içi `.claude/settings.json`). Aşağıdaki örnek
**prompt kipi** içindir; oturum kipi isterseniz `UserPromptSubmit` yerine `SessionStart`
yazın:

```json
{
  "hooks": {
    "UserPromptSubmit": [
      {
        "hooks": [
          {
            "type": "command",
            "async": true,
            "command": "powershell -NoProfile -ExecutionPolicy Bypass -File \"C:/path/to/AI-Agent-Notification-Hub/scripts/claude/atn-hook.ps1\""
          }
        ]
      }
    ],
    "Notification": [
      {
        "hooks": [
          {
            "type": "command",
            "async": true,
            "command": "powershell -NoProfile -ExecutionPolicy Bypass -File \"C:/path/to/AI-Agent-Notification-Hub/scripts/claude/atn-hook.ps1\""
          }
        ]
      }
    ],
    "Stop": [
      {
        "hooks": [
          {
            "type": "command",
            "async": true,
            "command": "powershell -NoProfile -ExecutionPolicy Bypass -File \"C:/path/to/AI-Agent-Notification-Hub/scripts/claude/atn-hook.ps1\""
          }
        ]
      }
    ],
    "StopFailure": [
      {
        "hooks": [
          {
            "type": "command",
            "async": true,
            "command": "powershell -NoProfile -ExecutionPolicy Bypass -File \"C:/path/to/AI-Agent-Notification-Hub/scripts/claude/atn-hook.ps1\""
          }
        ]
      }
    ],
    "Interrupt": [
      {
        "hooks": [
          {
            "type": "command",
            "command": "powershell -NoProfile -ExecutionPolicy Bypass -File \"C:/path/to/AI-Agent-Notification-Hub/scripts/claude/atn-hook.ps1\""
          }
        ]
      }
    ]
  }
}
```

`"async": true` Claude Code'un hook'u beklememesini sağlar; `Interrupt` olayında yok sayılır.

macOS/Linux'ta komut yerine:

```json
"command": "/path/to/scripts/claude/atn-hook.sh"
```

> **Windows'ta `powershell` mi `pwsh` mi?** Yukarıdaki örnek Windows'ta her zaman kurulu olan
> `powershell` (5.1) kullanır. PowerShell 7 kuruluysa `pwsh` de olur; kurulu değilken `pwsh`
> yazarsanız hook hiç çalışmaz ve hata da görmezsiniz.
>
> `.ps1` dosyaları **BOM'lu UTF-8** olmalıdır. PowerShell 5.1, BOM'suz `.ps1`'i ANSI kabul eder
> ve Türkçe karakterler bozulur (`·` → `Â·`). Dosyaları düzenlerken BOM'u koruyun.

### Hook davranışı hakkında

- **Oturumu asla düşürmez.** Tüm hatalar yutulur, çıkış kodu her zaman `0`.
- **Ağı beklemez.** Her istek önce `~/.atn/queue` altına yazılır; ayrı ve penceresiz bir
  süreç (`atn-hook -Flush`) kuyruğu sırayla yollar. Aynı anda tek gönderici çalışır
  (`~/.atn/send.lock`).
- **API kapalıyken olay kaybolmaz.** Gönderici on dakika kadar yeniden dener, sonra sıradaki
  hook olayı devralır. Görevler `externalId` ile idempotent açıldığı için tekrar gönderim
  kopya görev üretmez. Kuyruk en fazla 200 kayıt ve 7 gün tutar. `401`, `429` ve `502`-`504`
  beklenir; `400`/`404` gibi kalıcı hatalar kuyruktan düşürülür.
- **Süreler doğru kalır.** Her kayıt olayın kendi zamanını (`occurredAt`) taşır; üç saat geç
  ulaşan dört dakikalık görev panelde yine dört dakikadır.
- **Kuyruk sırası korunur.** Yeniden denenecek ilk hatada gönderim durur; yoksa görev
  kapatma isteği, kendisinden önce gelmesi gereken oluşturma isteğinden önce gidebilir.
  İsteklerin yolu `{{ext:<externalId>}}` işaretçisi taşır ve gönderim sırasında görevin
  kimliğiyle değiştirilir. Görev panelden silinmişse kayıt düşürülür.
- **Olaylar sırayla işlenir** (`~/.atn/hook.lock`): eşzamansız çalışan `Stop`, kendisinden
  önce gelen `UserPromptSubmit` bitmeden başlamaz.
- **Token tüketimi oturum kaydından okunur.** Olayla gelen `transcript_path` dosyası
  (JSONL) taranır, `message.usage` alanları toplanır ve görev kapanırken API'ye yazılır.
  İki tuzak vardır, ikisi de ele alınmıştır:
  - Aynı yanıt kayda birden çok satır olarak yazılabiliyor (ölçülen bir oturumda 129
    `usage` satırına karşılık 73 benzersiz yanıt). `message.id` ile tekilleştirilmezse
    tüketim neredeyse iki katı raporlanır.
  - Transcript oturum boyunca tek dosyadır, prompt kipinde ise her istem ayrı görevdir.
    Durum dosyasındaki `usageLine` imleci, her görevin nereden saymaya başlayacağını
    tutar; olmasaydı her görev oturumun başından itibaren her şeyi sayardı.

  `atn-hook.sh` bunun için `jq` ya da `python3` arar (Windows'ta `python3` çoğu kez
  Microsoft Store kısayoludur; hook yorumlayıcının gerçekten çalıştığını sınar). İkisi de
  yoksa token alanları hiç gönderilmez — görev yine açılıp kapanır. `atn-hook.ps1`'in ek
  gereksinimi yoktur.
- **Yapılandırma yoksa çalışmaz.** `~/.atn/config` veya `ATN_KEY` yoksa hiçbir şey yapmaz.
- **Arka plan işleri görev açmaz.** Arka plandaki bir iş bitince ya da bir alt ajan mesaj
  yollayınca Claude Code oturumu `<task-notification>` veya `<agent-message …>` ile
  başlayan bir metinle uyandırır ve bu metin de `UserPromptSubmit` olayından geçer. Hook onu istem saymaz: görev açılmaz, bildirim
  gitmez, açık görev kapanmaz. O sırada açık görev yoksa turun `Stop` olayı da sessiz
  geçer ve turun token tüketimi hiçbir göreve yazılmaz. Claude bu turda izin ya da girdi
  isterse `Notification` yine telefonu titretir.
- **Türkçe istemler bozulmaz.** PowerShell 5.1 stdin'i konsolun OEM kod sayfasıyla çözer
  (Türkçe Windows'ta `ibm857`), Claude Code ise UTF-8 gönderir; hook bu çözümü geri sarıp
  metni UTF-8 olarak yeniden okur. Yoksa görev başlıkları `gÃ¶rev` diye kaydedilir.
- Görevler `timeoutMinutes = 720` ile açılır: 12 saat sinyal gelmezse oturum çökmüş sayılır
  ve görev zaman aşımına düşer.
- **API hatasından sonra kendiliğinden süren tur sessizdir.** Görev `StopFailure` ile zaten
  kapanmıştır; devam eden turun `Stop` olayı ikinci bir görev ya da bildirim üretmez.
- Teşhis için hook stderr'e tek satır hata yazar (`claude --debug` ile görürsünüz) ve
  `~/.atn/hook.log` dosyasına kuyruk hareketlerini yazar.

### Kesintiler

Yanıtı durdurma düğmesiyle (ya da Esc / Ctrl+C) kestiğinizde `Stop` olayı çalışmaz. Yeni
Claude Code sürümleri bunun yerine `Interrupt` olayını yollar; hook görevi onunla kapatır ve
`~/.atn/hook.log` dosyasına `kesinti olayi` satırı yazar.

Eski sürümlerde bu olay yoktur: görev açık kalır ve telefona bildirim düşmez. Günlükte o
satırı görmüyorsanız gözcüyü kurun. İkisi birden çalışırsa sorun olmaz; ikinci gelen açık
görev bulamaz ve sessizce çıkar.

`claude/atn-watch.ps1` oturum kaydına düşen şu satırı arar:

```json
{"type":"user","message":{"role":"user","content":[{"type":"text","text":"[Request interrupted by user]"}]}}
```

Bir araç çalışırken durdurduğunuzda metin `[Request interrupted by user for tool use]` olur;
gözcü ikisini de tanır.

Gözcü `~/.claude/projects` altındaki kayıtları saniyede bir yoklar, bu satırı görür görmez
hook'u `UserInterrupt` olayıyla çağırır. Ölçülen gecikme: ~1 saniye.

Telefona düşen bildirim normal bitişten ayrılır:

```
🟣 AcmeStore · Refactor auth
Görev tamamlandı · Kullanıcı durdurdu
Süre: 4 dk 12 sn · 7 dosya
main@abc1234 · DEV-PC
```

Mor renk "yarıda kesildi" demek (yeşil "işini bitirdi", kırmızı "patladı"). Gerekçe alt
satıra değil durum metninin yanına yazılır: telefonlar bildirimi kısa gösterirken alt
satırları kırpıyor. Panelde de aynı ayrım var — görev listesinde mor **Durduruldu** rozeti
çıkar.

Durum yine `Succeeded` kalır. İş yarıda kesilse de o ana kadar yapılanlar geçerlidir;
başarısız işaretlemek panel istatistiklerini yanıltırdı. Ayrım `interruptedByUser` alanında
tutulur — özetteki metne bakarak karar vermek kırılgan olurdu.

```powershell
.\scripts\service\install-watcher.ps1 -StartNow    # oturum açılışında da başlar
```

Ayrıntılar:

- **Yalnızca gerçek kesinti sayılır.** Aynı metin bir araç sonucunun ya da bir istemin
  içinde de geçebilir; gözcü satırı JSON olarak çözer ve `type=user` + tek `text` parçası
  tam olarak bu iki imzadan birine eşitse tetikler. Metni içeren araç çıktıları görevi kapatmaz.
- **Açık istem görevi yoksa hiçbir şey yapmaz.** Aksi hâlde bomboş bir "Claude Code
  oturumu" görevi açılıp anında kapanırdı.
- **Açılışta geçmiş kesintiler yeniden bildirilmez.** Yeni görülen dosyalar sondan
  izlenmeye başlar.
- Günlük: `~/.atn/watch.log`. Kaldırmak için
  `Unregister-ScheduledTask -TaskName 'AI Task Notifier Watcher' -Confirm:$false`.
- Gözcü çalışmıyorsa kesinti yine kaybolmaz, sadece gecikir: bir sonraki istem geldiğinde
  hook eski görevi zaten kapatır.

> Gözcü şu an yalnızca PowerShell tarafında var. `atn-hook.sh` `UserInterrupt` olayını
> anlıyor, yani bir bash gözcüsü yazılırsa hook tarafında değişiklik gerekmez.

### Test

```bash
echo '{"hook_event_name":"UserPromptSubmit","session_id":"deneme-1","cwd":"'"$PWD"'","prompt":"deneme istemi"}' \
  | ./scripts/claude/atn-hook.sh
```

```powershell
@{ hook_event_name='UserPromptSubmit'; session_id='deneme-1'; cwd=$PWD.Path.Replace('\','/'); prompt='deneme istemi' } |
  ConvertTo-Json -Compress | powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\claude\atn-hook.ps1
```

Ardından `http://localhost:5130/swagger` üzerinden `GET /api/tasks` ile görevi görebilirsiniz.
Aynı `session_id` ile `Stop` göndererek görevi kapatabilir, `~/.atn/state` altındaki durum
dosyasının silindiğini doğrulayabilirsiniz.

Kuyruğu denemek için aynı komutu **API kapalıyken** çalıştırın: `~/.atn/queue` altında bir
kayıt oluşur. API'yi açıp hook'u tekrar çalıştırdığınızda kuyruk boşalır ve kaçan istem
göreve dönüşür.

---

## Backend'i sürekli açık tutmak

> **Yerel servis düz HTTP dinler.** `run-backend.ps1` bu yüzden `Security__UseSecureCookies`
> ayarını kapatır: açık kalsaydı tarayıcı oturum çerezini saklamaz ve panelde giriş, hata
> vermeden başarısız olurdu (istek 200 döner, sonraki istek 401). Sunucuya açılan HTTPS
> kurulumu bu script'i kullanmaz, orada ayar varsayılanda kalır.

Hook, backend kapalıyken olayı sessizce kuyruğa yazar — hata görmezsiniz, bildirim de
gelmez. Backend'i oturum açılışında arka planda başlatın:

```powershell
.\scripts\service\install-autostart.ps1
Start-ScheduledTask -TaskName 'AI Task Notifier Backend'   # ilk sefer için, elle
```

Script iki şey yapar:

1. Backend'i **Release** olarak `~/.atn/service` altına yayımlar. Ayrı klasör olması şart:
   çalışan süreç `bin/Debug` dosyalarını kilitlerse `dotnet build` ve `dotnet test` patlar.
2. Oturum açılışında `run-backend.ps1`'i çağıran bir Görev Zamanlayıcı görevi kaydeder.
   Launcher, 5130 zaten dinleniyorsa hiçbir şey yapmaz — iki backend aynı SQLite dosyasına
   yazmasın.

Veritabanı paylaşılır: yayımlanmış sürüm de `backend/src/AiTaskNotifier.Api/data/aitasknotifier.db`
dosyasını açar. API anahtarı ve ntfy kanalı orada durur; başka dosya açılırsa anahtarınız çalışmaz.

```powershell
Get-ScheduledTaskInfo -TaskName 'AI Task Notifier Backend'      # son çalışma sonucu
Stop-Process -Name AiTaskNotifier.Api                           # elle durdur
Unregister-ScheduledTask -TaskName 'AI Task Notifier Backend' -Confirm:$false   # kaldır
```

Kod değiştirdikten sonra `install-autostart.ps1`'i tekrar çalıştırın; yayım tazelenir.
Yayım sırasında çalışan süreç dosyaları kilitliyorsa önce `Stop-Process` ile durdurun.
