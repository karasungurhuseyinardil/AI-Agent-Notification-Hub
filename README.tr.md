# AI Task Notifier

[English](README.md) · **Türkçe**

Claude Code (ve diğer AI agent'lar) uzun süren görevler çalıştırırken bilgisayar başında
beklemeyi bırakın. Görev bittiğinde, hata aldığında veya belirli bir aşamaya geldiğinde
telefonunuza bildirim düşer.

Backend çekirdeği, ntfy bildirimi, `atn` CLI'ı, Claude Code hook entegrasyonu, React yönetim
paneli, Android uygulaması, taşınabilir tek dosya sürüm, kullanıcı girişli bulut dağıtımı, çok
kullanıcılı veri yalıtımı, veri saklama ve yedekleme, Prometheus metrikleri, trend/hata
analitiği, canlı akış, GitHub/GitLab entegrasyonu, VS Code eklentisi ve agent adaptörleri
çalışıyor.

Yol haritası: [docs/ROADMAP.md](docs/ROADMAP.md) · Mimari: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) ·
API: [docs/API.md](docs/API.md) · Canlıya alma: [docs/DEPLOY.md](docs/DEPLOY.md) ·
Metrik / analitik / yedek: [docs/METRICS.md](docs/METRICS.md) ·
Script'ler: [scripts/README.md](scripts/README.md) · Mobil: [mobile/README.md](mobile/README.md)

Üç kurulum biçimi var; hangisini seçeceğiniz nereden erişmek istediğinize bağlı:

| | Nereden erişilir | Veritabanı | Giriş |
|---|---|---|---|
| **Bulut** ([DEPLOY.md](docs/DEPLOY.md)) | her yerden, HTTPS | Supabase (PostgreSQL) | e-posta + parola |
| **Taşınabilir exe** | o bilgisayardan | exe'nin yanında SQLite | yok (yalnızca localhost) |
| **Geliştirme** | o bilgisayardan | repo içinde SQLite | yok (yalnızca localhost) |

---

## Buluta alma (Render + Supabase)

Adım adım kurulum: **[docs/DEPLOY.md](docs/DEPLOY.md)**. Özet:

1. Supabase'te ücretsiz PostgreSQL projesi açın, bağlantı dizesini alın.
2. Render'da **New → Blueprint** ile bu depoyu seçin; [`render.yaml`](render.yaml) servisi tanımlar.
3. Bağlantı dizesini, panel e-postanızı ve parolanızı Render'ın sorduğu alanlara girin.
4. Hook'ları yeni adrese bağlayın: `ATN_URL=https://<ad>.onrender.com`.

`main` dalına her push yeni dağıtım tetikler; GitHub Actions aynı push'ta testleri, panel
derlemesini ve Docker imajını koşturur.

---

## Taşınabilir sürüm (kurulum yok)

Başka bir bilgisayarda çalıştırmanın en kısa yolu. Çıktı tek bir `.exe`: panel, API ve
varsayılan yapılandırma içindedir, hedef makinede .NET veya Node kurulu olmasına gerek yoktur.

```powershell
.\scripts\build-portable.ps1          # -> dist\portable\AiTaskNotifier.exe (~51 MB)
```

Çıktıda exe'nin yanında `agent-scripts\` klasörü de gelir: Claude Code hook'ları, `atn`
CLI'ı ve kesinti gözcüsünün kurulum script'i.

Klasörü kopyalayın, exe'yi çift tıklayın, <http://localhost:5130> adresini açın. İlk açılışta
API anahtarı ve ntfy konusu exe'nin yanındaki `ILK-CALISTIRMA.txt` dosyasına yazılır —
paneldeki anahtar kutusuna oradaki değeri yapıştırın. Ayrıntılar çıktıdaki `BENIOKU.txt`'de.

Parolanızı unuttuysanız uygulamayı kapatıp `AiTaskNotifier.exe --reset-password <e-posta>`
çalıştırın; yeni parolayı sorar. Ağdan erişilemez, yalnızca o bilgisayarın başında çalışır.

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

### PostgreSQL ile denemek (docker compose)

Canlıdaki kurulumu makinede birebir çalıştırır: API + panel tek kapsayıcıda, yanında
PostgreSQL. SQLite'ta geçen bir sorgu Postgres'te patlayabiliyor; dağıtımdan önce görmenin
en ucuz yolu bu.

```bash
cp .env.example .env        # POSTGRES_PASSWORD'ü doldurun (openssl rand -hex 16)
docker compose up --build   # http://localhost:5130 · üretilen parola ve anahtar günlükte
docker compose down         # durdur (veri kalır) · -v ile veri de silinir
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
cp .env.example .env.local     # backend'in ürettiği anahtarı yazın; atlanırsa panel sorar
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

### Android uygulaması

Görevleri telefondan izler; sunucuda Firebase kuruluysa bildirimleri de ntfy olmadan alır.
Kurulum, derleme ve Firebase adımları: [mobile/README.md](mobile/README.md).

---

## Claude Code ile Kullanım (otomatik)

Hook'ları kurun, bir daha hiçbir şey yazmayın:

- **Her istem bir görev açar** ve "Görev başladı" bildirimi düşer (prompt kipi).
- **Claude izin isterken** telefonunuz titrer — başka odadayken en çok işe yarayan bu.
- **İş bittiğinde** "Görev tamamlandı" gelir (değişen dosya sayısı dâhil).
- **Yanıtı siz durdurursanız** mor renkli "Görev tamamlandı · Kullanıcı durdurdu" gelir.
  Yeni Claude Code sürümleri bunun için `Interrupt` olayı yollar; eskilerinde gözcü gerekir:
  `.\scripts\service\install-watcher.ps1 -StartNow` · [ayrıntı](scripts/README.md#kesintiler)
- **Claude API hatasıyla biten tur** (kota, sunucu hatası) kırmızı "hata" bildirimi üretir.
- **Token tüketimi** aynı bildirimde: o maddenin tüketimi, altında günlük ve son 7 günlük
  toplam. Ayrıntı: [Token tüketimi](#token-tüketimi).
- **Bildirime dokununca** panelde o görevin ayrıntısı açılır — `Panel:BaseUrl` doluysa.
- **Başlangıç bildirimleri fazlaysa** kanalın en düşük önceliğini `Default` yapın
  (Bildirimler → kanal → *En düşük öncelik*): "görev kuyruğa alındı" satırları düşer,
  bekleyen ve biten görev bildirimleri gelmeye devam eder. Eşik agent'ın `notify` isteğini
  de bağlar — kanalın sahibi neyin telefonuna düşeceğine karar verir.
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
  -d '{"title":"Refactor","project":"AcmeStore","branch":"main","agentName":"claude-code"}' \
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
🟢 AcmeStore · Refactor
Görev tamamlandı
Süre: 18 dakika · 12 dosya · Test 38/38
main@abc1234 · DEV-PC
```

Hata durumunda:

```bash
curl -X POST http://localhost:5130/api/tasks/$TASK/complete \
  -H "X-Api-Key: $ATN_KEY" -H "Content-Type: application/json" \
  -d '{"success":false,"errorMessage":"NullReferenceException","errorFile":"CustomerService.cs","errorLine":284}'
```

```
🔴 AcmeStore · Refactor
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
🟢 AcmeStore · Refactor auth
Görev tamamlandı
Süre: 4 dk 12 sn · 7 dosya
main@abc1234 · DEV-PC
Token: 3.8M · Bugün 6.2M · 7 gün 41.7M
Kota 5 saat: %12 · sıfırlanma 4sa 37dk
Kota 7 gün: %2 · sıfırlanma 5g 15sa
```

- **Token:** yalnızca o madde. Dört kalemin toplamıdır: girdi, çıktı, önbelleğe yazılan,
  önbellekten okunan. Claude Code'da hacmin büyük kısmı önbellek kalemlerindedir;
  yalnızca girdi/çıktı sayılsaydı tüketim olduğundan çok küçük görünürdü.
- **Bugün:** UTC takvim gününün başından beri — paneldeki "Bugünkü Görevler" ile aynı pencere.
- **7 gün:** takvim haftası değil, son 7 günün kayan penceresi. Pazartesi sabahı sıfırlanmaz.
- Biten görev kendi bildirimindeki günlük toplama dâhildir.
- Kalem kalem döküm: panelde görev ayrıntısı → "Token & Maliyet Analizi".
- **Kota (isteğe bağlı, varsayılan kapalı):** Claude aboneliğinizin doluluk oranı —
  `/usage` ekranındaki iki pencerenin aynısı. Açmak için `~/.atn/config` dosyasına
  `QUOTA=1` ekleyin. Açıkken hook, Claude Code oturum belirtecinizle
  `api.anthropic.com/api/oauth/usage` adresini okur ve yüzdeleri göreve `metadata` olarak
  yazar; belirteç ATN sunucusuna gönderilmez. Bu uç nokta belgelenmemiştir, haber
  verilmeden değişebilir. Yanındaki `sıfırlanma`
  o pencerenin sıfırlanmasına kalan süredir; sıfırlanma anı gelmezse yalnızca yüzde
  basılır. Kota okunamazsa (oturum kapalı, ağ yok) satırlar hiç çıkmaz.

Sayılar oturum kaydından okunur, tahmin edilmez. Aynı yanıt kayda birden çok satır olarak
yazılabildiği için `message.id` ile tekilleştirilir; her görev bir önceki maddenin bittiği
satırdan devam eder, aynı tüketim iki göreve yazılmaz.

Bash hook'u (`atn-hook.sh`) bunun için `jq` ya da `python3` kullanır. İkisi de yoksa görev
yine açılır ve bildirim yine düşer, sadece token satırları çıkmaz — yanlış sayı göndermek
yerine hiç göndermemek tercih edildi. PowerShell hook'unun ek bir gereksinimi yoktur.

**Maliyet (USD)** model başına yerleşik fiyat tablosundan hesaplanır (`Pricing:Models` ile
ezilebilir). Çağıran `costUsd` gönderirse o değer korunur; göndermezse sunucu token'lardan
türetir. Modeli tabloda olmayan görevler toplama katılmaz ve panelde "fiyatlanmadı" olarak
ayrıca sayılır — bilinmeyen bir modeli rastgele fiyatla toplamak raporu sessizce yanlış
yapardı.

### Kaybolan görevler

Bir agent çökerse görev sonsuza dek "çalışıyor" görünmez: zaman aşımı gözcüsü
`Tasks:Monitoring:DefaultTimeoutMinutes` (varsayılan 120) boyunca sinyal göndermeyen
görevleri `TimedOut` yapar ve bildirir. Görev başına `timeoutMinutes` ile değiştirilir,
`0` kapatır. Claude Code görevleri 12 saat kullanır. Yedi gün sessiz kalan görev ise her
durumda bildirimsiz iptal edilir.

---

## Canlı akış

Panel görev değişikliklerini `GET /api/tasks/stream` üzerinden anlık alır (SSE). Kontrol
Paneli başlığındaki **CANLI** rozeti bağlantının açık olduğunu söyler; akış varken yoklama
10 saniyeden 60 saniyelik emniyet kemerine iner, kopunca kendiliğinden geri gelir ve üstel
geri çekilmeyle yeniden bağlanır.

Terminalden de izlenebilir:

```bash
curl -N -H "X-Api-Key: $ATN_KEY" http://localhost:5130/api/tasks/stream
```

Akış yalnızca isteği yapan kullanıcının görevlerini taşır. Yayın bellek içidir: kopan
istemci aradaki olayları kaçırır ve yeniden bağlanınca listeyi baştan okur.

---

## GitHub / GitLab

Agent uzak adresi bildiriyorsa (Claude hook'u ve adaptörler kendiliğinden bildiriyor) görev
ayrıntısında **commit, dal ve PR/MR bağlantıları** tıklanabilir olur. Bağlantılar kayda
yazılmaz, yanıt üretilirken uzak adresten hesaplanır. Tanınmayan bir sunucuda yalnızca depo
adresi çıkar: uydurulmuş bir yol, çalışmayan bir bağlantı demek olurdu.

**Görev sonucunu PR'a yorum olarak** yazdırmak için Bildirimler ekranından `GitHub` ya da
`GitLab` kanalı ekleyin:

| Ayar | Değer |
|---|---|
| Depo | `sahip/depo` (GitLab'de `grup/depo` ya da sayısal proje kimliği) |
| Erişim jetonu | GitHub: `ghp_...` · GitLab: `glpat_...` (`api` kapsamı) |
| API adresi | Boş bırakın; şirket içi kurulumda kendi adresinizi yazın |
| Yedek issue no | Görev bir PR'a bağlı değilken yorumun yazılacağı issue |

Yorumun yazılacağı depo **kanal ayarında** durur, görevden okunmaz — aksi hâlde herhangi bir
agent istediği depoya yorum yazdırabilirdi. Hedef PR numarası görevden gelir (hook `gh` CLI
kuruluysa dalın açık PR'ını sorar); ne PR ne de yedek issue varsa bildirim sessizce atlanır.

---

## Editör ve diğer agent'lar

- **VS Code eklentisi** ([editor/vscode/](editor/vscode/)): durum çubuğunda aktif ve bekleyen
  görev sayısı, canlı akıştan beslenir. Anahtar `SecretStorage`'da tutulur.
- **Cursor / Windsurf**: komut sarmalayıcısı — `scripts/adapters/atn-wrap.sh "Test" -- npm test`.
- **OpenAI / Gemini / kendi Python döngünüz**: bağımlılıksız istemci
  ([scripts/adapters/atn.py](scripts/adapters/atn.py)); `with task(...)` bloğu görevi açar,
  kapatır ve hata durumunda `Failed` yapar.

Ayrıntı: [scripts/adapters/README.md](scripts/adapters/README.md)

---

## İzleme, analitik ve yedekleme

Ayrıntı: **[docs/METRICS.md](docs/METRICS.md)**. Özet:

- **Trend ve hata analizi** panelde Kontrol Paneli'nin altındadır: gün gün başarı oranı,
  ortalama süre ve en sık görülen hata sınıfları. Aynı veri
  `GET /api/dashboard/analytics?days=14` ile alınabilir. Hatalar ham metinle değil imzayla
  gruplanır — yol, satır ve kimlik gibi her koşuda değişen parçalar düşürülmezse liste bir
  kez görülmüş yüz satıra dönerdi.
- **Prometheus** `GET /metrics` adresini kazır (kimlik doğrulaması ister, `TaskRead` yeter).
  Hazır Grafana panosu: [docs/grafana/atn-dashboard.json](docs/grafana/atn-dashboard.json).
- **Yedek** SQLite kurulumlarında `VACUUM INTO` ile alınır: günde bir kez otomatik, ayrıca
  `POST /api/backups` ile elle. Son 7 dosya saklanır. PostgreSQL'de uç nokta 400 döner;
  yedeği `pg_dump` ile siz alırsınız (Supabase'in ücretsiz planında yedek yoktur).

---

## Proje Yapısı

```
backend/               ASP.NET Core 9 Web API — Clean Architecture (Domain/Application/Infrastructure/Api)
scripts/               atn CLI (PowerShell + bash)
scripts/build-portable.ps1  Taşınabilir tek dosya sürümü üretir      (Sprint 4)
scripts/build-icon.ps1      Uygulama simgesini (atn.ico) üretir
scripts/claude/        Claude Code hook köprüsü + kesinti gözcüsü
scripts/adapters/      Cursor/Windsurf sarmalayıcısı + Python istemcisi   (Sprint 7)
editor/vscode/         VS Code eklentisi                                  (Sprint 7)
scripts/service/       Backend'i oturum açılışında başlatan Görev Zamanlayıcı kurulumu
docs/                  Mimari, yol haritası, API referansı, Bruno koleksiyonu
docs/DEPLOY.md         Render + Supabase kurulumu                    (Sprint 5)
docs/METRICS.md        Prometheus, analitik ve yedekleme             (Sprint 9-10)
docs/grafana/          İçe aktarılabilir Grafana panosu              (Sprint 10)
docs/openapi/          Üretilmiş OpenAPI sözleşmesi — web tipleri buradan çıkar
web/                   React + Vite yönetim paneli                   (Sprint 3)
mobile/                Flutter Android uygulaması                    (Sprint 6)
Dockerfile             Panel + API tek kapsayıcıda                   (Sprint 5)
docker-compose.yml     Yerel yığın: API + PostgreSQL                 (Sprint 9)
render.yaml            Render Blueprint tanımı                       (Sprint 5)
.github/workflows/     CI: testler, panel derlemesi, Docker imajı    (Sprint 5)
```

Yayım sırasında panel derlemesi `backend/src/AiTaskNotifier.Api/wwwroot` altına kopyalanır
ve derlemeye gömülür; bu klasör depoya girmez. `wwwroot` yoksa uygulama yalnızca API olarak
çalışır; Swagger açıksa kök adres `/swagger`'a yönlendirir, kapalıysa kök adres boştur.

## Geliştirme

```bash
cd backend
dotnet tool restore          # swagger CLI (sözleşme üretimi için)
dotnet build                 # tüm çözümü derle
dotnet test                  # 101 birim + 118 tümleşik test

# Migration'lar sağlayıcı başına ayrı derlemelerde tutulur; ikisini de eklemek gerekir.
dotnet ef migrations add <Ad> --project src/AiTaskNotifier.Infrastructure \
                              --startup-project src/AiTaskNotifier.Api \
                              --output-dir Persistence/Migrations

Persistence__Provider=Postgres \
Persistence__ConnectionString="Host=localhost;Database=atn;Username=postgres;Password=x" \
dotnet ef migrations add <Ad> --project src/AiTaskNotifier.Migrations.Postgres \
                              --startup-project src/AiTaskNotifier.Api \
                              --output-dir Migrations
```

> İki sağlayıcının migration'ları neden ayrı derlemelerde: EF Core bir derlemede tek bir
> model anlık görüntüsü bekler. Aynı yere konsalardı `dotnet ef` hangi görüntüyü baz
> alacağını ayırt edemez, üretilen migration'lar birbirinin üstüne yazardı.

> Migration ekledikten sonra **yeniden derleyin**: `dotnet ef` komutu migration dosyasını
> derlemeden *sonra* yazar, bu yüzden eski çıktı yeni migration'ı içermez.

Migration'lar açılışta otomatik uygulanır (`Persistence:AutoMigrate`).
Veritabanı: `backend/src/AiTaskNotifier.Api/data/aitasknotifier.db`

## Yapılandırma

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `Persistence:Provider` | `Sqlite` | `Sqlite` ya da `Postgres` |
| `Persistence:ConnectionString` | `Data Source=data/aitasknotifier.db` | Bağlantı dizesi |
| `Security:BootstrapApiKey` | *(boş)* | Boşsa anahtar üretilir ve bir kez günlüğe yazılır |
| `Security:AllowRegistration` | `true` | Ziyaretçiler giriş ekranından kendi hesabını açabilir mi |
| `Email:ApiKey` | *(boş)* | Brevo API anahtarı (`xkeysib-`). Doluysa gönderim HTTPS üzerinden yapılır |
| `Email:Host` | *(boş)* | SMTP sunucusu; yalnızca `ApiKey` boşken kullanılır |
| `Email:FromAddress` | *(boş)* | Gönderen adresi; sağlayıcıda doğrulanmış olmalı |
| `Email:AppBaseUrl` | *(boş)* | Sıfırlama bağlantısının adresi (ör. `https://ad.onrender.com`) |
| `Email:ResetTokenLifetimeMinutes` | `60` | Sıfırlama bağlantısının ömrü |
| `Security:BootstrapUserEmail` | *(boş)* | Doluysa panel giriş ekranı gösterir; boşsa API anahtarı kipinde kalır |
| `Security:BootstrapUserPassword` | *(boş)* | Boşsa parola üretilir ve ilk çalıştırma dosyasına yazılır |
| `Security:SessionLifetimeDays` | `14` | Oturum çerezinin ömrü |
| `Security:UseSecureCookies` | *(ortama göre)* | Çerez yalnızca HTTPS'te gitsin mi. Development dışında açık |
| `Security:RateLimitPerMinute` | `300` | API anahtarı başına dakikalık istek sınırı |
| `Panel:BaseUrl` | *(boş)* | Panelin dış adresi. Doluysa bildirime dokununca görev ayrıntısı açılır; boşsa `Email:AppBaseUrl` kullanılır |
| `Notifications:Ntfy:Topic` | *(boş)* | Boşsa gizli bir konu üretilir |
| `Notifications:Fcm:ServiceAccountJson` | *(boş)* | Firebase servis hesabı (JSON ya da base64). Boşsa mobil uygulama anlık bildirim almaz; `ServiceAccountPath` ile dosya da verilebilir |
| `Notifications:Fcm:Client:*` | *(boş)* | Uygulamaya verilen `AppId`, `ApiKey`, `SenderId` |
| `Notifications:Dispatcher:MaxAttempts` | `5` | Bildirim yeniden deneme sayısı |
| `Tasks:Monitoring:DefaultTimeoutMinutes` | `120` | Sessiz kalan görevin zaman aşımı; `0` kapatır |
| `Tasks:Monitoring:AbandonAfterDays` | `7` | Bu kadar gün sessiz kalan görev bildirimsiz iptal edilir; `0` kapatır |
| `Retention:TaskDays` | `90` | Bitmiş görevlerin saklanma süresi; `0` görev temizliğini kapatır |
| `Retention:NotificationDays` | `30` | Bildirim kayıtlarının saklanma süresi; `0` kapatır |
| `Retention:Enabled` | `true` | Temizlik servisi; kapalıyken hiçbir kayıt silinmez |
| `Backup:Enabled` | `true` | Zamanlanmış yedek turu; kapalıyken yalnızca elle yedek alınır |
| `Backup:Directory` | `backups` | Yedeklerin yazıldığı dizin (göreli yol çalışma dizinine göre) |
| `Backup:IntervalHours` | `24` | Zamanlanmış yedekler arası süre |
| `Backup:RetainCount` | `7` | Saklanan yedek sayısı; tavanı aşan en eskiler silinir, `0` temizliği kapatır |
| `Backup:RunOnStartup` | `false` | Açılışta da yedek alınsın mı |
| `Pricing:Models:<model>:InputPerMillion` | *(yerleşik tablo)* | Model fiyatını ezer. Girdi/çıktı için `OutputPerMillion` de var |
| `Pricing:CacheWriteMultiplier` | `1.25` | Önbelleğe yazmanın girdi fiyatına oranı |
| `Pricing:CacheReadMultiplier` | `0.10` | Önbellekten okumanın girdi fiyatına oranı |
| `Hosting:UseForwardedHeaders` | `false` | Ters vekil arkasında gerçek istemci IP'sini `X-Forwarded-For`'dan oku |
| `Swagger:AlwaysOn` | `false` | Swagger UI ve `swagger.json`. Yalnızca `Development` ortamında kendiliğinden açılır; başka ortamda açmak için `true` verin |

Ortam değişkeni olarak da verilebilir: `Notifications__Ntfy__Topic=...`

## Kimlik doğrulama

İki ayrı yol var ve birbirlerinin yerine geçmezler:

- **Panel oturumu** — e-posta + parola ile giriş, httpOnly `SameSite=Strict` çerez.
  Parolalar PBKDF2-HMAC-SHA256 ile 600.000 turda türetilir; 10 hatalı denemede hesap
  15 dakika kilitlenir. İlk kullanıcı `Security:BootstrapUserEmail` ile açılır; sonrakiler
  giriş ekranındaki **Kayıt ol** sekmesinden ya da yönetici tarafından eklenir.
- **API anahtarı** — `X-Api-Key` başlığı. Hook'lar ve `atn` CLI'ı bunu kullanır.
  Her anahtar bir kullanıcıya aittir; anahtarla açılan görev o kullanıcının panelinde çıkar.

İsteme yanlışlıkla yapıştırılan anahtar, parola ve özel anahtarlar **kaydedilmeden
`[gizlendi]` ile maskelenir**; böylece ne veritabanına ne telefondaki bildirime düşer.
En iyi çabadır: biçimi tanınmayan kısa bir parola yakalanmayabilir.

`Security:BootstrapUserEmail` boşsa hiç kullanıcı oluşturulmaz ve panel eski davranışına
döner: tarayıcıda saklanan API anahtarıyla çalışır. Yerel ve taşınabilir kurulum bu kipte
kalır — panel zaten yalnızca localhost'tan erişilebilir olduğu için giriş ekranı zorlamak
gereksiz sürtünme olurdu.

Oturum çerezini imzalayan Data Protection anahtarları veritabanında saklanır; kapsayıcı
yeniden başladığında oturumlar düşmez.

## Çok kullanıcı

Aynı kurulumu birden fazla kişi kullanabilir. **Görevler, API anahtarları ve bildirim
kanalları yalnızca sahibine görünür** — yönetici dâhil kimse başkasının verisini göremez.
Yalıtım depo sorgularına tek tek yazılmamış, EF Core global sorgu filtresiyle veri
modeline bağlanmıştır; yeni bir sorgu eklerken unutulması mümkün değildir.

| Rol | Yapabildiği |
|---|---|
| **Üye** (`Member`) | Kendi görevleri, anahtarları, kanalları |
| **Yönetici** (`Admin`) | Aynısı + hesap açma/kapatma, rol değiştirme, parola sıfırlama |

- İlk kullanıcı yöneticidir. Yeni hesaplar ya ziyaretçinin kendisi tarafından (giriş
  ekranındaki **Kayıt ol** sekmesi) ya da yönetici tarafından **Kullanıcılar** ekranından
  açılır. Kayıtla açılan hesap **her zaman üye** rolündedir; kimse kendini yönetici yapamaz.
- Kayıt `Security:AllowRegistration` ile kapatılabilir. Kayıt denemeleri IP başına dakikada
  10 istekle sınırlıdır.
- Yönetici kendi hesabını pasife alamaz ve kendi rolünü kaldıramaz; tek yöneticili bir
  kurulum yanlış bir tıklamayla kilitlenemesin.
- Hesap silme yoktur: kullanıcı silinseydi görevleri ya birlikte giderdi ya da sahipsiz
  kalıp hiçbir hesaba görünmezdi. Erişimi kesmek için hesap pasife alınır — bu, o hesabın
  **API anahtarlarını da** geçersiz kılar, agent'lar da durur.
- Yeni açılan hesabın bildirim kanalı yoktur; kendi ntfy konusunu panelden tanımlar ya da
  mobil uygulamayla giriş yapar.

Yükseltme: mevcut kayıtlar migration sırasında var olan ilk kullanıcıya bağlanır ve o
kullanıcı yönetici yapılır. Kullanıcısız kurulumda (yerel, taşınabilir) hiçbir şey
değişmez; sahiplik alanı boş kalır ve filtre uygulanmaz.

## Güvenlik Notları

- API anahtarı hiçbir zaman ham hâlde saklanmaz; yalnızca SHA-256 hash'i tutulur.
- **ntfy konu adı bir paroladır.** Konuyu bilen herkes bildirimlerinizi okuyabilir ve
  o konuya mesaj gönderebilir. Tahmin edilebilir bir ad (`build-bildirimleri` gibi) kullanmayın.
- Sunucuyu internete açacaksanız önüne TLS sonlandıran bir ters vekil koyun; API anahtarı
  düz HTTP üzerinde açık gider.
