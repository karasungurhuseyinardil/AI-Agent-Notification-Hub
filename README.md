# AI Task Notifier

Claude Code (ve diğer AI agent'lar) uzun süren görevler çalıştırırken bilgisayar başında
beklemeyi bırakın. Görev bittiğinde, hata aldığında veya belirli bir aşamaya geldiğinde
telefonunuza bildirim düşer.

**Sprint 1–4 tamamlandı** — backend çekirdeği, ntfy bildirimi, `atn` CLI'ı, Claude Code
hook entegrasyonu, React yönetim paneli ve taşınabilir tek dosya sürüm çalışıyor.

Yol haritası: [docs/ROADMAP.md](docs/ROADMAP.md) · Mimari: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) ·
API: [docs/API.md](docs/API.md) · Script'ler: [scripts/README.md](scripts/README.md)

---

## Taşınabilir sürüm (kurulum yok)

Başka bir bilgisayarda çalıştırmanın en kısa yolu. Çıktı tek bir `.exe`: panel, API ve
varsayılan yapılandırma içindedir, hedef makinede .NET veya Node kurulu olmasına gerek yoktur.

```powershell
.\scripts\build-portable.ps1          # -> dist\portable\AiTaskNotifier.exe (~51 MB)
```

Klasörü kopyalayın, exe'yi çift tıklayın, <http://localhost:5130> adresini açın. İlk açılışta
API anahtarı ve ntfy konusu exe'nin yanındaki `ILK-CALISTIRMA.txt` dosyasına yazılır —
paneldeki anahtar kutusuna oradaki değeri yapıştırın. Ayrıntılar çıktıdaki `BENIOKU.txt`'de.

Veritabanı ve günlükler exe'nin yanındaki `data\` ve `logs\` klasörlerinde durur; sisteme
hiçbir şey yazılmaz, kaldırmak için klasörü silmek yeterlidir. Klasörün tamamını
kopyalarsanız görev geçmişiniz de taşınır.

---

## Hızlı Başlangıç (geliştirme)

```bash
cd backend
dotnet run --project src/AiTaskNotifier.Api
```

İlk açılışta konsola iki kritik satır yazılır — **ikisini de kopyalayın**:

```
[WRN] İlk API anahtarı üretildi. ŞİMDİ KOPYALAYIN, bir daha gösterilmeyecek: atn_...
[WRN] Varsayılan ntfy kanalı oluşturuldu. Telefonunuzdaki ntfy uygulamasında bu konuya
      abone olun: https://ntfy.sh/atn-XXXXXXXX (konu otomatik üretildi — gizli tutun)
```

1. Telefonunuza [ntfy](https://ntfy.sh/) uygulamasını kurun.
2. Yukarıdaki konuya abone olun.
3. Swagger'ı açın: <http://localhost:5130/swagger>

Anahtarı ve konuyu kendiniz belirlemek isterseniz `appsettings.json`:

```json
"Security":      { "BootstrapApiKey": "atn_kendi_anahtariniz" },
"Notifications": { "Ntfy": { "Topic": "kendi-gizli-konunuz" } }
```

### Çalıştığını doğrulayın

```bash
curl -X POST http://localhost:5130/api/notifications/test \
  -H "X-Api-Key: ATN_ANAHTARINIZ" -H "Content-Type: application/json" \
  -d '{"channel":"Ntfy"}'
```

Telefonunuz titremeli.

### Web arayüzü

```bash
cd web
npm install
cp .env.example .env.local     # geliştirme anahtarı; atlanırsa panel anahtarı sorar
npm run dev
```

Vite dev sunucusu backend'i de otomatik başlatır (5130 zaten dinleniyorsa dokunmaz), yani
ayrıca `dotnet run` yazmanız gerekmez. Vite'ı kapatınca başlattığı backend de kapanır.

- `ATN_AUTOSTART_BACKEND=0` → otomatik başlatmayı kapatır, backend'i kendiniz yönetirsiniz.
- `ATN_BACKEND_LOGS=all` → backend'in DBG/VRB satırları da Vite konsoluna basılır (varsayılan: gizli).

Backend kapalıyken arayüz kilitlenmez; panel sıfır değerlerle açılır ve üstte çevrimdışı
bandı çıkar.

Panelin API anahtarı `localStorage`'da tutulur. `.env.local` yoksa açılışta anahtar
sorulur — üretim derlemesinde hiçbir anahtar gömülü değildir. Ayrıntı:
[web/README.md](web/README.md).

---

## Claude Code ile Kullanım (otomatik)

Hook'ları kurun, bir daha hiçbir şey yazmayın:

- **Her istem bir görev açar** ve "Görev başladı" bildirimi düşer (prompt kipi).
- **Claude izin isterken** telefonunuz titrer — başka odadayken en çok işe yarayan bu.
- **İş bittiğinde** "Görev tamamlandı / Madde bitti." gelir (değişen dosya sayısı dâhil).
- **Token tüketimi** aynı bildirimde: o maddenin tüketimi, altında günlük ve son 7 günlük
  toplam. Ayrıntı: [Token tüketimi](#token-tüketimi).
- Kurulum ve `settings.json` örneği: [scripts/README.md](scripts/README.md)

Backend kapalıyken hook olayı sessizce kuyruğa yazar ve bildirim gelmez; bunu bir kez
çözün:

```powershell
.\scripts\service\install-autostart.ps1     # oturum açılışında arka planda başlar
```

## `atn` komut satırı

Elle sarmalamak istediğiniz işler için:

```bash
atn start "Full build" --kind Build
if dotnet build && dotnet test; then atn done; else atn fail "build patladı"; fi
```

Git bağlamını (proje, branch, commit, değişen dosya sayısı) kendisi yakalar.
Açık görev, çalışma dizinine göre hatırlanır — iki projede paralel görev açabilirsiniz.

## Ham API ile kullanım

Üç istek yeter. Görev başlat:

```bash
TASK=$(curl -s -X POST http://localhost:5130/api/tasks \
  -H "X-Api-Key: $ATN_KEY" -H "Content-Type: application/json" \
  -d '{"title":"Refactor","project":"Cosmalyze","branch":"main","agentName":"claude-code"}' \
  | jq -r .id)
```

Ara durum bildir (bildirim göndermez, sadece kaydeder):

```bash
curl -X POST http://localhost:5130/api/tasks/$TASK/status \
  -H "X-Api-Key: $ATN_KEY" -H "Content-Type: application/json" \
  -d '{"status":"tests_running"}'
```

Bitir — **telefona bildirim burada gider**:

```bash
curl -X POST http://localhost:5130/api/tasks/$TASK/complete \
  -H "X-Api-Key: $ATN_KEY" -H "Content-Type: application/json" \
  -d '{"success":true,"changedFileCount":12,"testsPassed":38,"testsTotal":38}'
```

Telefonda görünen:

```
🟢 Cosmalyze · Refactor
Görev tamamlandı
Süre: 18 dakika
Dosya: 12
Test: 38/38
Branch: main
```

Hata durumunda:

```bash
curl -X POST http://localhost:5130/api/tasks/$TASK/complete \
  -H "X-Api-Key: $ATN_KEY" -H "Content-Type: application/json" \
  -d '{"success":false,"errorMessage":"NullReferenceException","errorFile":"CustomerService.cs","errorLine":284}'
```

```
🔴 Cosmalyze · Refactor
Görev başarısız
CustomerService.cs:284
NullReferenceException
Süre: 3 dk 12 sn
```

Tüm uç noktalar: [docs/API.md](docs/API.md) · Bruno koleksiyonu: [docs/bruno/](docs/bruno/)

## Token tüketimi

Claude Code hook'u her madde bittiğinde oturum kaydını (`transcript_path`) okur ve o
maddenin token tüketimini göreve yazar. Telefona düşen bildirim şöyle görünür:

```
🟢 Cosmalyze · Refactor auth
Görev tamamlandı
Süre: 4 dk 12 sn
Dosya: 7
Token: 3.8M
Bugün: 6.2M · 7 gün: 41.7M
Usage
Session (5hr) 12% Resets in 4h 37m
Weekly (7 day) 2% Resets in 5d 15h
```

- **Token:** yalnızca o madde. Dört kalemin toplamıdır: girdi, çıktı, önbelleğe yazılan,
  önbellekten okunan. Claude Code'da hacmin büyük kısmı önbellek kalemlerindedir;
  yalnızca girdi/çıktı sayılsaydı tüketim olduğundan çok küçük görünürdü.
- **Bugün:** UTC takvim gününün başından beri — paneldeki "Bugünkü Görevler" ile aynı pencere.
- **7 gün:** takvim haftası değil, son 7 günün kayan penceresi. Pazartesi sabahı sıfırlanmaz.
- Biten görev kendi bildirimindeki günlük toplama dâhildir.
- Kalem kalem döküm: panelde görev ayrıntısı → "Token & Maliyet Analizi".
- **Usage:** Claude aboneliğinizin kota doluluğu — `/usage` ekranındaki iki pencerenin
  aynısı. Hook, oturum kimlik bilgilerinizle `api.anthropic.com/api/oauth/usage`
  adresini okur ve yüzdeleri göreve `metadata` olarak yazar. Yanındaki `Resets in`
  o pencerenin sıfırlanmasına kalan süredir; sıfırlanma anı gelmezse yalnızca yüzde
  basılır. Kota okunamazsa (oturum kapalı, ağ yok) satırlar hiç çıkmaz.

Sayılar oturum kaydından okunur, tahmin edilmez. Aynı yanıt kayda birden çok satır olarak
yazılabildiği için `message.id` ile tekilleştirilir; her görev bir önceki maddenin bittiği
satırdan devam eder, aynı tüketim iki göreve yazılmaz.

Bash hook'u (`atn-hook.sh`) bunun için `jq` ya da `python3` kullanır. İkisi de yoksa görev
yine açılır ve bildirim yine düşer, sadece token satırları çıkmaz — yanlış sayı göndermek
yerine hiç göndermemek tercih edildi. PowerShell hook'unun ek bir gereksinimi yoktur.

**Maliyet (USD) hesaplanmaz.** Fiyatlandırma tablosu projede yok; `costUsd` alanı API'ye
kendiniz gönderirseniz saklanır ve panelde gösterilir.

### Kaybolan görevler

Bir agent çökerse görev sonsuza dek "çalışıyor" görünmez: zaman aşımı gözcüsü
`Tasks:Monitoring:DefaultTimeoutMinutes` (varsayılan 120) boyunca sinyal göndermeyen
görevleri `TimedOut` yapar ve bildirir. Görev başına `timeoutMinutes` ile değiştirilir,
`0` kapatır (Claude oturum görevleri bunu kullanır).

---

## Proje Yapısı

```
backend/               ASP.NET Core 9 Web API — Clean Architecture (Domain/Application/Infrastructure/Api)
scripts/               atn CLI (PowerShell + bash)
scripts/build-portable.ps1  Taşınabilir tek dosya sürümü üretir      (Sprint 4)
scripts/claude/        Claude Code hook köprüsü
scripts/service/       Backend'i oturum açılışında başlatan Görev Zamanlayıcı kurulumu
docs/                  Mimari, yol haritası, API referansı, Bruno koleksiyonu
docs/openapi/          Üretilmiş OpenAPI sözleşmesi — web tipleri buradan çıkar
web/                   React + Vite yönetim paneli                   (Sprint 3)
```

Yayım sırasında panel derlemesi `backend/src/AiTaskNotifier.Api/wwwroot` altına kopyalanır
ve derlemeye gömülür; bu klasör depoya girmez. `wwwroot` yoksa uygulama yalnızca API olarak
çalışır ve kök adres Swagger'a yönlendirir.

## Geliştirme

```bash
cd backend
dotnet tool restore          # swagger CLI (sözleşme üretimi için)
dotnet build                 # tüm çözümü derle
dotnet test                  # 72 birim + 49 tümleşik test
dotnet ef migrations add <Ad> --project src/AiTaskNotifier.Infrastructure \
                              --startup-project src/AiTaskNotifier.Api \
                              --output-dir Persistence/Migrations
```

> Migration ekledikten sonra **yeniden derleyin**: `dotnet ef` komutu migration dosyasını
> derlemeden *sonra* yazar, bu yüzden eski çıktı yeni migration'ı içermez.

Migration'lar açılışta otomatik uygulanır (`Persistence:AutoMigrate`).
Veritabanı: `backend/src/AiTaskNotifier.Api/data/aitasknotifier.db`

## Yapılandırma

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `Persistence:Provider` | `Sqlite` | Veritabanı sağlayıcısı |
| `Persistence:ConnectionString` | `Data Source=data/aitasknotifier.db` | Bağlantı dizesi |
| `Security:BootstrapApiKey` | *(boş)* | Boşsa anahtar üretilir ve bir kez günlüğe yazılır |
| `Security:RateLimitPerMinute` | `300` | API anahtarı başına dakikalık istek sınırı |
| `Notifications:Ntfy:Topic` | *(boş)* | Boşsa gizli bir konu üretilir |
| `Notifications:Dispatcher:MaxAttempts` | `5` | Bildirim yeniden deneme sayısı |
| `Tasks:Monitoring:DefaultTimeoutMinutes` | `120` | Sessiz kalan görevin zaman aşımı; `0` kapatır |

Ortam değişkeni olarak da verilebilir: `Notifications__Ntfy__Topic=...`

## Güvenlik Notları

- API anahtarı hiçbir zaman ham hâlde saklanmaz; yalnızca SHA-256 hash'i tutulur.
- **ntfy konu adı bir paroladır.** Konuyu bilen herkes bildirimlerinizi okuyabilir ve
  o konuya mesaj gönderebilir. Tahmin edilebilir bir ad (`build-bildirimleri` gibi) kullanmayın.
- Sunucuyu internete açacaksanız önüne TLS sonlandıran bir ters vekil koyun; API anahtarı
  düz HTTP üzerinde açık gider.
