# Canlıya Alma — Render + Supabase

Uygulamayı internete açık bir adrese taşır. Sonuçta `https://<ad>.onrender.com` üzerinden
giriş yapılan bir panel ve Claude Code hook'larının bildirim gönderdiği bir API olur;
localhost'a bağımlılık kalmaz.

**Mimari:** GitHub kodu tutar ve her push'ta Render'ı tetikler. Render Docker imajını
derleyip çalıştırır. Veritabanı Supabase'te (yönetilen PostgreSQL) durur. Bildirim yine
ntfy üzerinden telefona gider.

```
GitHub (kod) ──push──> Render (Docker: API + panel) ──> Supabase (PostgreSQL)
                              │
                              └──> ntfy.sh ──> telefon
```

Veritabanının Render'da olmamasının sebebi: ücretsiz katmanda Render'ın diski kalıcı
değildir ve PostgreSQL örneği 30 gün sonra düşer. Supabase'in ücretsiz katmanı kalıcıdır.

---

## 1. Supabase — veritabanı

1. <https://supabase.com> üzerinde ücretsiz hesap açın, **New project** deyin.
2. Bölge olarak size yakın olanı seçin (Frankfurt / `eu-central-1`).
3. Veritabanı parolasını **kaydedin** — bir daha gösterilmez.
4. Proje açıldıktan sonra: **Project Settings → Database → Connection string → .NET**
   sekmesinden bağlantı dizesini kopyalayın.

> **Havuzlayıcıyı (pooler) kullanın.** Supabase'in doğrudan bağlantı adresi (`db.<ref>.supabase.co`)
> yalnızca IPv6 üzerinden açılır ve Render'dan erişilemez. `.NET` sekmesindeki dize
> `.pooler.supabase.com` içeriyorsa doğrudur.
>
> Host'un başındaki küme adını **panelde ne yazıyorsa aynen** kopyalayın: yeni projeler
> `aws-1-<bölge>`, eski projeler `aws-0-<bölge>` üzerinde duruyor. Yanlış kümeye bağlanmak
> parola hatası değil, "tenant/user ... not found" hatası verir — havuzlayıcı o projeyi
> tanımıyor demektir.

Dize şuna benzer:

```
Host=aws-1-eu-central-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.abcdefghijklm;Password=PAROLANIZ;SSL Mode=Require;Trust Server Certificate=true
```

Tablolar elle oluşturulmaz: uygulama ilk açılışta migration'ları kendi uygular
(`Persistence:AutoMigrate`).

---

## 2. Render — uygulama

1. <https://render.com> üzerinde GitHub hesabınızla giriş yapın.
2. **New → Blueprint** deyin ve bu depoyu seçin. Render depodaki
   [`render.yaml`](../render.yaml) dosyasını okuyup servisi kendisi tanımlar.
3. Sorulan gizli değerleri doldurun:

| Değişken | Ne yazılacak |
|---|---|
| `Persistence__ConnectionString` | 1. adımdaki Supabase dizesi |
| `Security__BootstrapUserEmail` | Panele gireceğiniz e-posta |
| `Security__BootstrapUserPassword` | Panel parolanız (en az 12 karakter) |
| `Security__BootstrapApiKey` | Hook'ların kullanacağı anahtar. `atn_` ile başlayan uzun ve rastgele bir dize üretin; boş bırakırsanız uygulama üretir ve günlüğe bir kez yazar |
| `Notifications__Ntfy__Topic` | ntfy konu adınız — **bu bir paroladır**, tahmin edilebilir bir şey yazmayın |

4. **Apply** deyin. İlk derleme birkaç dakika sürer.

Servis ayağa kalkınca `https://<ad>.onrender.com` adresini açın; giriş ekranı gelmeli.
2. adımda verdiğiniz e-posta ve parolayla girin.

### Ücretsiz katmanın iki sonucu

- **Uyuma:** 15 dakika istek almayan servis uyur. Sonraki istek onu uyandırır ama
  30–60 saniye bekler ve bu sürede Render'ın kendi "service waking up" sayfası görünür.
  Hook'lar bunu biliyor: uzak adres kullanıldığında zaman aşımı otomatik olarak
  60 saniyeye çıkıyor, yani ilk bildirim gecikir ama kaybolmaz.
  Uyumayı önlemek için aşağıya bakın.
- **Zaman aşımı gözcüsü uyurken çalışmaz.** Uygulama uyuduğu sürece "sessiz kalan görevi
  `TimedOut` yap" kontrolü de durur. `render.yaml` bu yüzden toleransı 240 dakikaya
  çıkarıyor: uyanınca hâlâ süren görevler yanlışlıkla düşmesin.

Bu ikisi rahatsız ederse Render'ın Starter katmanı (aylık 7 USD) uyumayı kaldırır.

### Servisi uyanık tutma (ücretsiz)

Dışarıdan düzenli aralıkla `/health/ready` yoklanırsa servis hiç uyumaz. Uç nokta kimlik
istemez.

**`/health` değil `/health/ready` yoklayın.** İkisi ayrı işe bakar:

| Uç nokta | Ne yapar | Kim kullanır |
|---|---|---|
| `/health` | Yalnızca sürecin ayakta olduğuna bakar, veritabanına dokunmaz | Render'ın kendi sağlık yoklaması (`healthCheckPath`) |
| `/health/ready` | Veritabanına gerçek bir bağlantı açar | Dışarıdaki uyanık-tutma cron'u |

Fark önemli: Supabase'in ücretsiz katmanı **hareketsiz** projeyi ~7 gün sonra duraklatır ve
uyanan servis `tenant/user ... not found` ile çöker. `/health/ready` her turda Supabase'e
bağlanır, yani tek yoklama hem Render'ı hem veritabanını uyanık tutar. `/health` bunu
yapmaz — o yoklamayla Render ayakta kalır ama veritabanı yine duraklar.

Render'ın `healthCheckPath` ayarı `/health` olarak kalmalı: oraya veritabanına bağlı bir
kontrol koyulursa Supabase'in tek bir kesintisi Render'a servisi öldürtür.

**Saat bütçesine dikkat.** Ücretsiz katman ayda **750 örnek saati** verir. 7/24 uyanık
tutmak ≈ 730 saat eder, yani sınıra yapışırsınız ve aşarsanız Render servisi ay sonuna
kadar askıya alır. Bu yüzden yoklamayı çalışma saatlerinizle sınırlayın: günde 18 saat
≈ 558 saat/ay, rahat pay bırakır. Kalan saatlerde servis uyur ve ilk istek onu uyandırır.

GitHub Actions bu iş için uygun değil: depo private ise Free plan ayda 2.000 Actions
dakikası verir, 10 dakikalık yoklama ise 4.320 dakika ister.

**cron-job.org ile kurulum** (ücretsiz, kart istemez):

1. <https://console.cron-job.org> üzerinde hesap açın.
2. **Create cronjob** deyin.
3. **Title:** `AI Task Notifier — uyanık tut`
4. **URL:** `https://<ad>.onrender.com/health/ready`
5. **Execution schedule → Every 10 minutes**, ardından saat aralığını daraltın
   (ör. 07:00–01:00). Zaman dilimini `Europe/Istanbul` seçin.
6. **Save**.

Doğrulama: birkaç tur sonra işin geçmişinde `200 Healthy` yanıtlarını görmelisiniz. Paneli
açtığınızda Render'ın bekleme sayfası artık çıkmamalı. Yanıt `503` ise servis ayakta ama
veritabanına ulaşamıyor demektir — Supabase tarafına bakın.

Supabase panelindeki proje kartında son etkinlik tarihi her tur tazelenmeli; duraklatma
sayacı böylece hiç dolmaz.

Aynısı UptimeRobot ile de yapılabilir; oradaki karşılığı 5 dakikalık HTTP(s) monitörüdür.

---

## 3. Parola sıfırlama e-postası (isteğe bağlı)

Bu adımı atlarsanız her şey çalışır; yalnızca "Parolamı unuttum" bağlantısı panelde
görünmez ve parolaları **Kullanıcılar** ekranından yönetici sıfırlar.

> **SMTP kullanmayın.** Render'ın ücretsiz katmanı giden 25/465/587 portlarını
> [kapatıyor](https://render.com/changelog/free-web-services-will-no-longer-allow-outbound-traffic-to-smtp-ports).
> Kapalı portta bağlantı reddedilmez, yanıtsız kalır; panel zaman aşımı dolana kadar
> "Gönderiliyor" durumunda asılı kalır. Gönderim bu yüzden HTTPS API üzerinden yapılıyor.

**1. Brevo hesabı açın** (<https://www.brevo.com>, ücretsiz katman günde 300 e-posta).

**2. Gönderen adresini doğrulayın.** Hesap menüsü → **Senders, Domains & Dedicated IPs** →
**Senders** → **Add a sender**. Brevo o adrese doğrulama bağlantısı gönderir; tıklayın.
Alan adınız varsa **Domains** sekmesinden onu doğrulamak teslim edilebilirliği artırır.

**3. API anahtarı üretin.** Hesap menüsü → **SMTP & API** → **API Keys** sekmesi →
**Generate a new API key**. Anahtar `xkeysib-` ile başlar.

> SMTP sekmesindeki `xsmtpsib-` anahtarı **başka bir şeydir** ve burada çalışmaz.

**4. Render'da üç değişken tanımlayın:**

| Değişken | Örnek |
|---|---|
| `Email__ApiKey` | `xkeysib-...` |
| `Email__FromAddress` | doğruladığınız gönderen adresi |
| `Email__AppBaseUrl` | `https://<ad>.onrender.com` |

Üçü de zorunlu; biri eksikse sıfırlama akışı kapalı sayılır.

<details>
<summary>Kendi sunucunuzda SMTP kullanmak isterseniz</summary>

Giden portların açık olduğu bir ortamda `Email__ApiKey` yerine SMTP alanlarını doldurun;
kod `ApiKey` boşsa otomatik olarak SMTP yoluna geçer.

| Değişken | Örnek |
|---|---|
| `Email__Host` | `smtp-relay.brevo.com` |
| `Email__Port` | `587` |
| `Email__UserName` | `xxxxxx@smtp-brevo.com` |
| `Email__Password` | `xsmtpsib-...` |

Brevo SMTP'de ayrıca **Authorized IPs** listesine gönderim yapacak IP'leri eklemeniz
gerekir; API yolunda böyle bir kısıt yoktur.

</details>

> **`AppBaseUrl` neden yapılandırmadan okunuyor?** Bağlantı isteğin `Host` başlığından
> üretilseydi, saldırgan sahte bir başlıkla sıfırlama tetikleyip e-postadaki bağlantının
> kendi alan adını göstermesini sağlayabilirdi; gerçek kullanıcı tıkladığında belirtecini
> saldırgana vermiş olurdu.

Doğrulama: `GET /api/auth/status` yanıtında `"passwordResetEnabled": true` görünmeli ve
giriş ekranında **Parolamı unuttum** bağlantısı çıkmalı. Çıkmıyorsa üç zorunlu alandan
biri boştur.

Gönderim başarısız olursa hata Render günlüğüne Brevo'nun yanıtıyla birlikte yazılır —
en sık sebepler doğrulanmamış gönderen adresi, yanlış anahtar türü ve dolan kota.

---

## 4. Claude Code hook'larını sunucuya bağlama

Hook'lar iki değer okur. Yerel makinenizde bunları güncelleyin:

```powershell
# Windows
setx ATN_URL "https://<ad>.onrender.com"
setx ATN_KEY "<Security__BootstrapApiKey degeriniz>"
```

```bash
# macOS / Linux
export ATN_URL="https://<ad>.onrender.com"
export ATN_KEY="<Security__BootstrapApiKey degeriniz>"
```

Ya da `~/.atn/config` dosyasına:

```
URL=https://<ad>.onrender.com
KEY=atn_...
```

Doğrulama:

```bash
curl -X POST https://<ad>.onrender.com/api/notifications/test \
  -H "X-Api-Key: $ATN_KEY" -H "Content-Type: application/json" \
  -d '{"channel":"Ntfy"}'
```

Telefonunuz titremeli. İlk istek uygulamayı uyandıracağı için yavaş olabilir.

Artık yerel backend'e gerek yok: `scripts/service/install-autostart.ps1` ile kurduğunuz
Görev Zamanlayıcı görevi varsa kaldırabilirsiniz.

```powershell
Unregister-ScheduledTask -TaskName 'AI Task Notifier Backend' -Confirm:$false
```

### Android uygulamasını bağlama (isteğe bağlı)

Uygulama girişte yalnızca sunucu adresini ister. Anlık bildirim için bir Firebase projesi
gerekir; adımlar [mobile/README.md](../mobile/README.md#anlık-bildirim-firebase) içinde. Render'da
dört değişken girilir: `Notifications__Fcm__ServiceAccountJson`, `Notifications__Fcm__Client__AppId`,
`Notifications__Fcm__Client__ApiKey`, `Notifications__Fcm__Client__SenderId`.

---

## 5. Sonraki dağıtımlar

`main` dalına her push Render'da yeni bir dağıtım tetikler. GitHub Actions aynı push'ta
testleri, panel derlemesini ve Docker imajını koşturur — CI kırmızıysa Render'ın
dağıttığı sürüme güvenmeyin.

---

## 6. Yedek ve izleme

**Yedeği uygulama almaz.** `POST /api/backups` yalnızca SQLite kurulumlarında çalışır;
PostgreSQL'de `400` döner. **Supabase'in ücretsiz planında da yedek yoktur**; günlük yedek
Pro planla başlar. Ücretsiz plandaysanız ya da PostgreSQL kendi sunucunuzdaysa yedeği
düzenli olarak siz alın; Windows için hazır script var: [METRICS.md](METRICS.md#yedekleme).

Yedeğin var olduğunu sanmakla var olması arasındaki farkı kapatan tek şey geri yükleme
denemesidir; yılda bir kez boş bir veritabanına geri yükleyip panelin açıldığını görün.

**İzleme:** `GET /metrics` Prometheus biçiminde yayın yapar ve kimlik doğrulaması ister
(`TaskRead` yeten bir anahtar). Kazıyıcı ayarı ve hazır Grafana panosu:
[METRICS.md](METRICS.md). Ücretsiz katmanda servis uyuduğu için kazıma da o sürede boş
döner — grafikteki boşluklar kesinti değil, uyku olabilir.

---

## Güvenlik notları

- **Panel giriş ister, API anahtarı istemez.** Oturum httpOnly + `SameSite=Strict` +
  `Secure` bir çerezle taşınır; JavaScript çerezi okuyamaz, başka bir sitenin başlattığı
  istekler çerezi taşımaz.
- **Parolalar PBKDF2-HMAC-SHA256 ile 600.000 turda türetilir.** Art arda 10 hatalı
  denemeden sonra hesap 15 dakika kilitlenir; ayrıca IP başına dakikada 10 giriş denemesi
  sınırı vardır.
- **API anahtarları ayrı bir yol.** Hook'lar ve `atn` CLI'ı `X-Api-Key` ile gelir, panel
  oturumuyla ilgileri yoktur. Anahtar sızarsa panelden iptal edilir; oturumunuz etkilenmez.
- **Kayıt kapalıdır.** `render.yaml` `Security__AllowRegistration=false` verir; hesapları
  yönetici açar. Blueprint'i daha önce kurduysanız değer Render panelinde `true` kalmış
  olabilir, oradan kontrol edin. Açarsanız adresi bilen herkes hesap açabilir; açılan hesap
  üye rolündedir ve yalnızca kendi verisini görür. Kayıt denemeleri IP başına dakikada 10
  istekle sınırlıdır.
- **ntfy konu adı hâlâ bir paroladır.** Konuyu bilen herkes bildirimlerinizi okuyabilir.
  Bu, uygulamanın kimlik doğrulamasından bağımsızdır.
- **Swagger varsayılan olarak kapalı.** Yalnızca `ASPNETCORE_ENVIRONMENT=Development`
  iken kendiliğinden açılır; taşınabilir sürüm ve servis `Production` çalıştığı için
  orada da kapalıdır. Açmak isterseniz `Swagger__AlwaysOn=true`.

### Birden fazla kişi

Kurulum çok kullanıcılıdır: görevler, API anahtarları ve bildirim kanalları yalnızca
sahibine görünür, yönetici dâhil kimse başkasının verisini göremez. Hesapları panelin
**Kullanıcılar** ekranından yönetici açar; ayrıntı: [README](../README.tr.md#çok-kullanıcı).

Yükseltme yapıyorsanız migration mevcut kayıtları var olan ilk kullanıcıya bağlar ve o
hesabı yönetici yapar — panelde bir şey kaybolmaz.

---

## Sorun giderme

**Dağıtım "no open ports detected on 0.0.0.0" ile takılıyor.**
Uygulama kapsayıcı dışından erişilemeyen bir adrese bağlanmış. Log'da
`Now listening on: http://0.0.0.0:<port>` satırını arayın; `localhost` yazıyorsa
platformun bildirdiği `PORT` okunmamış demektir. Uygulama bu değeri
[`Program.cs`](../backend/src/AiTaskNotifier.Api/Program.cs) içinde yapılandırmanın en
üstüne yazar; `ASPNETCORE_URLS` ile geçersiz kılmak **çalışmaz**, çünkü
`appsettings.json`'daki `Urls` host yapılandırmasının üstüne biner.

**Panel açılıyor ama giriş ekranı yerine API anahtarı kutusu çıkıyor.**
`Security__BootstrapUserEmail` boş kalmış; uygulama kullanıcı oluşturmamış. Değeri girip
servisi yeniden başlatın.

**Giriş "E-posta veya parola hatalı" diyor ama doğru yazdığınıza eminsiniz.**
Kullanıcı yalnızca veritabanı boşken oluşturulur. Önce yanlış parolayla ayağa kalktıysa
Supabase'te `Users` tablosundaki satırı silip servisi yeniden başlatın.

**Giriş yapıyorsunuz, sayfa yenilenince tekrar giriş ekranı geliyor.**
Çerez saklanmıyor demektir. Adresi `https://` ile açtığınızdan emin olun; `Secure` çerez
düz HTTP üzerinden saklanmaz.

**Açılışta `XX000: (ENOTFOUND) tenant/user postgres.<ref> not found` ve ardından
"no open ports detected".**
Parola değil, **proje** bulunamıyor: havuzlayıcı bağlantı dizesindeki `<ref>` kimliğini
tanımıyor. Üç nedeni var; sırayla bakın:

1. **Yanlış küme/bölge.** Dizedeki host `aws-0-...` ama proje `aws-1-...` üzerinde (ya da
   tersi, ya da başka bölgede). Panelde **Project Settings → Database → Connection string
   → .NET** altındaki host'u olduğu gibi kopyalayın.
2. **Proje silinmiş ya da askıya alınmış.** Ücretsiz katmanda ~7 gün dokunulmayan
   projeler duraklatılır, sonra kaldırılır. `nslookup db.<ref>.supabase.co` "Non-existent
   domain" diyorsa proje yok ya da duraklatılmış: Supabase panelinden **Restore** deyin,
   proje gerçekten silinmişse yenisini açıp yeni dizeyi yazın. Tekrarlamaması için
   uyanık-tutma cron'unu `/health/ready` adresine kurun (bkz. "Servisi uyanık tutma").
3. **Kullanıcı adı bozulmuş.** `Username` tam olarak `postgres.<ref>` olmalı — nokta ve
   ref eksiksiz. Render'a yapıştırırken satır sonu ya da boşluk kaçmadığından emin olun.

Dizeyi düzelttikten sonra Render'da **Manual Deploy → Clear build cache & deploy** demeye
gerek yok; ortam değişkenini kaydetmek servisi zaten yeniden başlatır. Uygulama
veritabanına bağlanamazsa bilerek çöker (yarım yapılandırmayla ayakta kalıp sessizce veri
kaybetmesindense), Render de o yüzden port göremiyor.

**"relation ... does not exist" hatası.**
Migration'lar uygulanamamış. Bağlantı dizesindeki kullanıcının tablo oluşturma yetkisi
olmalı; Supabase'in verdiği `postgres.<ref>` kullanıcısında bu yetki vardır.

**Bildirim gelmiyor.**
Panelde **Bildirim Kanalları → Test Gönder** deyin. Kanal kapalıysa açın, konu adının
telefondaki ntfy aboneliğiyle birebir aynı olduğunu doğrulayın.
