# Roadmap

Her sprint sonunda **çalışan ve test edilebilir** çıktı var. Sprint'ler bağımsız değerli —
Sprint 1 bittiğinde ürün zaten günlük kullanılabilir durumda.

---

## Sprint 1 — Backend Çekirdeği + ntfy  ✅ HEDEF: kullanılabilir ürün

Çıktı: Claude Code `curl` ile task açar, status günceller, telefona ntfy bildirimi düşer.

- [x] Clean Architecture solution, 4 katman + 2 test projesi
- [x] Domain: `TaskRun`, `TaskLog`, `TaskStatusHistory`, `NotificationRecord`,
      `NotificationChannelConfig`, `ApiKey`, `AuditLog` + status state machine
- [x] EF Core 9 + SQLite, migration, seed
- [x] Repository + Unit of Work
- [x] `INotificationProvider` + `NtfyNotificationProvider`
- [x] Outbox dispatcher (BackgroundService, retry + exponential backoff)
- [x] API key authentication + scope, rate limiting
- [x] Global exception handler (ProblemDetails), FluentValidation, Serilog, Swagger
- [x] Health check
- [x] Endpoint'ler: task create/update/status/log/finish/cancel, list, detail,
      dashboard stats, provider test
- [x] Unit test: state machine + mesaj kurgusu

**Kabul kriteri:** `dotnet run` → Swagger açılır → task oluştur → `Succeeded` yap → telefonda bildirim.

---

## Sprint 2 — Sağlamlaştırma + Claude Entegrasyon Kiti  ✅ TAMAMLANDI

Çıktı: Claude Code'a kur-ve-unut entegrasyon.

- [x] Claude Code hook köprüsü (`scripts/claude/atn-hook.ps1` + `.sh`):
      `SessionStart`, `Notification`, `Stop`, `SessionEnd` — durum dosyası tutmadan,
      `externalId = claude-<session_id>` idempotency'si üzerinden
- [x] Tek satır helper: `atn start` / `status` / `log` / `done` / `fail` / `cancel` / `notify`
      (PowerShell + bash, Windows PowerShell 5.1 uyumlu)
- [x] Git bağlamı otomatik yakalama (repo, branch, commit, değişen dosya sayısı)
- [x] Idempotency key desteği (Sprint 1'de geldi, hook'lar bunun üzerine kuruldu)
- [x] Zaman aşımı gözcüsü: N dakika sessiz kalan görev → `TimedOut` + bildirim.
      Görev başına `timeoutMinutes` ile geçersiz kılınabilir; `0` kapatır
- [x] Tümleşik testler: `WebApplicationFactory` + gerçek SQLite dosyası (45 test)
- [x] `docs/API.md` + Bruno koleksiyonu (`docs/bruno/`)

**Yol boyunca düzeltilen hatalar:** paralel host'larda donmuş Serilog günlükçüsü,
kayıt anında okunan bağlantı dizesi (yapılandırma geçersiz kılmaları görünmüyordu),
aynı kanal için ikinci sağlayıcı kaydında çöken çözümleyici, Git Bash'te argv üzerinden
bozulan UTF-8 gövdeler.

---

## Sprint 3 — React Yönetim Paneli  ✅ TAMAMLANDI

Çıktı: tarayıcıdan tüm sistemin görünürlüğü.

- [x] Vite + React 19 + TS + Tailwind 4 + Radix iskelet, dark-first tema
- [x] TanStack Query (+ devtools)
- [x] Typed API client OpenAPI'dan üretiliyor: `npm run api:types` backend'i derler,
      `docs/openapi/swagger.json`'ı tazeler ve `web/src/lib/api-schema.ts`'i üretir.
      `types.ts` yalnızca takma ad tutar; alan adı değişince `tsc -b` patlar
- [x] Dashboard: aktif/bekleyen/başarılı/hatalı, bugünkü sayı, toplam süre, en uzun görev, son hata
- [x] Task List: arama + status/kind/onlyActive filtreleri, Task Detail (timeline, log viewer)
- [x] Sonsuz kaydırma (`useInfiniteQuery` + IntersectionObserver, 15'lik sayfalar)
- [x] Notification Providers ekranı + test gönderimi
- [x] API Key yönetimi (oluştur, kopyala-bir-kez, revoke)
- [x] Responsive, glass/rounded tasarım dili
- [x] Panel anahtarsız açılırsa kapatılamaz kutuyla anahtar ister

**Kapatılan güvenlik maddesi:** `DEFAULT_DEV_KEY = 'atn_dev_key_12345'` sabiti istemci
paketinden kaldırıldı. Geliştirme anahtarı artık `web/.env.local` içindeki
`VITE_ATN_DEV_API_KEY`'den okunur ve `import.meta.env.DEV` dalında durduğu için üretim
derlemesinde tamamen elenir. Doğrulandı: `dist/assets/*.js` içinde `atn_` geçmiyor.

**Codegen kurulurken çıkan ve düzeltilen sözleşme hataları:**
enum'lar swagger'da sayı olarak tarif ediliyordu (Swashbuckle minimal API'nin
`ConfigureHttpJsonOptions` ayarını görmüyor, MVC `JsonOptions`'ı okuyor) · nullable
referans alanları (`TaskRunSummaryResponse? LongestTask`) zorunlu görünüyordu
(`UseAllOfToExtendReferenceSchemas` + `SupportNonNullableReferenceTypes`) · elle yazılmış
tipler üç yerde gerçek sözleşmeden sapmıştı: `ApiKeyResponse.prefix/isRevoked` (gerçeği
`maskedKey`/`isActive`/`revokedAt`), `NotificationResponse.retryCount` (gerçeği
`attemptCount`) · dev proxy'de `'/api'` önek eşleşmesi panelin `/api-keys` sayfasını
backend'e yönlendiriyordu (`'^/api/'` oldu).

---

## Sprint 4 — Taşınabilir Tek Dosya Dağıtım  ✅ TAMAMLANDI

Çıktı: tek `.exe`, kur-gerektirmez. Flash belleğe at, başka PC'de çift tıkla, aynı panel açılır.

- [x] Backend panel'i kendi içinden servis ediyor (`wwwroot` + SPA fallback);
      panel ile API aynı köken, ayrı Vite sunucusuna gerek yok
- [x] `scripts/build-portable.ps1`: web'i derler, `wwwroot`'a gömer,
      self-contained tek dosya `win-x64` yayımı üretir (.NET kurulumu gerekmez)
- [x] Taşınabilir kip: veritabanı, günlük ve yapılandırma exe'nin yanındaki
      klasörde durur — makineye hiçbir şey yazılmaz
- [x] İlk açılışta üretilen API anahtarı ve ntfy konusu `ILK-CALISTIRMA.txt`'ye yazılır
      (penceresiz başlatmada konsol görülemiyordu)
- [x] `appsettings.json`'daki sabit `BootstrapApiKey` kaldırıldı — her kurulum
      kendi rastgele anahtarını üretir

---

## Sprint 5 — Buluta Çıkış + Kullanıcı Girişi  ✅ TAMAMLANDI

Çıktı: `https://<ad>.onrender.com` — her yerden erişilen, parola ile korunan panel.

- [x] Panel oturumu: e-posta + parola, httpOnly `SameSite=Strict` çerez.
      Parola PBKDF2-HMAC-SHA256, 600.000 tur; 10 hatalı denemede 15 dakika kilit,
      IP başına dakikada 10 deneme sınırı
- [x] İki kimlik yolu tek politikada birleşti: agent'lar `X-Api-Key`, panel çerez.
      Seçici şema hangisinin kullanılacağına isteğe bakarak karar veriyor
- [x] Kayıt uç noktası yok — kullanıcı yalnızca `Security:BootstrapUserEmail` ile açılır
- [x] Kullanıcı tanımlı değilse panel eski API anahtarı kipinde kalıyor;
      yerel ve taşınabilir kurulum giriş ekranı görmüyor
- [x] PostgreSQL sağlayıcısı + ayrı migration derlemesi (`AiTaskNotifier.Migrations.Postgres`)
- [x] Data Protection anahtarları veritabanında: kapsayıcı yeniden başlayınca oturumlar düşmüyor
- [x] Dockerfile (panel + API tek kapsayıcıda), `render.yaml` Blueprint
- [x] GitHub Actions: testler, panel derlemesi, Docker imajı
- [x] Hook'lar uzak adreste zaman aşımını 60 saniyeye çıkarıyor — ücretsiz katmanın
      uyandırma gecikmesi bildirimi düşürmesin

**Sprint 5'in bilinen sınırı** — tek kullanıcı varsayımı — Sprint 8'de kapatıldı.

**Sprint 5 sonrası eklendi — kesinti gözcüsü:** Claude Code, yanıt kullanıcı tarafından
durdurulduğunda hiçbir hook çalıştırmıyor (`Stop` belgelerinde "kullanıcı kesintisinde
çalışmaz" yazıyor, ayrı bir kesinti olayı da yok). Görev sonsuza dek "çalışıyor" kalıyor ve
bildirim düşmüyordu. `scripts/claude/atn-watch.ps1` oturum kayıtlarını izleyip
`[Request interrupted by user]` satırını görünce görevi **"Kullanıcı durdurdu."** özetiyle
kapatıyor; ölçülen gecikme ~1 saniye.

Kesinti normal bitişten görsel olarak ayrılıyor: bildirim mor (`🟣`), ilk satır
`Görev tamamlandı · Kullanıcı durdurdu`, panelde mor **Durduruldu** rozeti. Durum yine
`Succeeded` — iş yarıda kesilse de o ana kadar yapılanlar geçerli, başarısız işaretlemek
istatistikleri yanıltırdı. Ayrım `TaskRun.InterruptedByUser` alanında tutuluyor; özet
metnine bakarak karar vermek kırılgan olurdu.

Taşınabilir exe de bunu kapsıyor: gözcü ve kurulum script'i `agent-scripts\` altında
çıkıyor. Exe artık kendi simgesiyle geliyor (`scripts/build-icon.ps1` üretiyor).

Bu iş sırasında bulunan hata: `Get-PromptStatePath` oturum kimliğini `-replace` ile
temizliyordu. Bu operatör harf duyarsızdır ve eşleştirmeyi geçerli kültüre göre yapar;
Türkçe kültürde büyük `I` küçük harfe noktasız `ı` döndüğü için `[A-Za-z]` dışında sayılıp
alt çizgiyle değiştiriliyordu (`KESINTI` → `KES_NT_`). Büyük harf içeren bir oturum kimliği
iki farklı dosya adına çözülür ve görev bir daha bulunamazdı. `-creplace` ile düzeltildi.

---

## Sprint 6 — Flutter Mobil (Android)

Çıktı: cepte native uygulama.

- [x] E-posta + parola ya da API anahtarıyla giriş. Parola saklanmaz; telefona özel, panelden
      iptal edilebilen bir anahtar alınır ve Keystore ile şifreli durur
- [x] Özet (son 12 saatin zaman şeridi), görev listesi, ayrıntı, bildirim geçmişi, ayarlar
- [x] Uygulama açıkken canlı akış (SSE), çek-yenile, sunucuya ulaşılamayınca son veri
- [x] Backend: `MobileApp` kanalı, `/api/devices`, FCM HTTP v1 sağlayıcısı
- [x] Firebase ayarı uygulamaya gömülmez, sunucudan gelir: herkes kendi projesini kullanır
- [ ] Gerçek bir Firebase projesiyle uçtan uca bildirim denemesi
- [ ] iOS

**ntfy yerine neden FCM:** ntfy'nin canlı aboneliği uygulamanın arka planda sürekli açık
bağlantı tutmasını ister; Android bunu kısıtlar, pil tüketir. ntfy kanalı seçenek olarak kalır.

---

## Sprint 7 — Canlı Takip + Entegrasyonlar  ✅ TAMAMLANDI

- [x] **Canlı durum akışı — SignalR yerine SSE ile.** `GET /api/tasks/stream` görev
      değişikliklerini `text/event-stream` olarak yayıyor; panel bunu dinlerken yoklama
      10 saniyeden 60 saniyelik emniyet kemerine indi. Taşıma seçimi bilinçli: akış tek
      yönlü, dolayısıyla hub'ın çift yönlü makinesi ve `@microsoft/signalr` bağımlılığı
      karşılığında bir şey vermiyordu. Asıl belirleyici kimlik doğrulama: tarayıcı
      WebSocket el sıkışmasına özel başlık koyamıyor, yani anahtar sorgu dizesinden
      geçmek zorunda kalırdı ve sorgu dizeleri vekil/sunucu günlüklerine düşer. SSE'de
      `fetch` isteğe `X-Api-Key` başlığını normal şekilde koyuyor.
      Yayın bellek içi ve tek süreç kapsıyor; birden fazla örnek çalıştıran bir kurulum
      araya dağıtım katmanı (Redis vb.) ister. Dinleyici kuyruğu sınırlı ve dolduğunda en
      eski olay düşüyor — sınırsız kuyruk, arka planda donmuş tek bir sekmenin süreci
      belleğe boğması demekti; kaçan olay ise yalnızca bir tazeleme gecikmesi, çünkü panel
      kopuşta listeyi baştan okuyor
- [x] **GitHub / GitLab: commit bağlantısı.** Agent uzak adresi (`git remote get-url origin`)
      metadata olarak bildiriyor; `RepositoryLinks` onu tarayıcı adresine çevirip commit, dal
      ve PR/MR bağlantılarını üretiyor. Bağlantılar kayda yazılmıyor, yanıt üretilirken
      hesaplanıyor: depo taşınırsa kayıt değil kural değişir. GitLab tüm alt yollarını
      `/-/` altında tutuyor, GitHub tutmuyor — ayırıcı olmadan adres aynı adı taşıyan bir alt
      gruba çözülebiliyordu. Tanınmayan sunucuda yalnızca depo adresi dönüyor; uydurulmuş bir
      yol, çalışmayan bir bağlantı demekti
- [x] **GitHub / GitLab: PR yorumu.** Görev sonucu `GitHub` ve `GitLab` bildirim kanallarıyla
      PR/MR'a yorum olarak düşüyor. Hedef önce görevin PR numarasından, o yoksa kanaldaki
      yedek issue numarasından çözülüyor; ikisi de yoksa kayıt kalıcı hata sayılıp
      düşürülüyor (hedefsiz kaydı yeniden denemek her turda aynı sonucu verirdi). Depo adı
      kanal ayarında duruyor, görevden okunmuyor: aksi hâlde herhangi bir agent istediği
      depoya yorum yazdırabilirdi. Gönderim isteğin saatler sonrasına düşebildiği için hedef
      bilgisi `NotificationRecord.ContextJson` ile kayda taşınıyor — sağlayıcının gönderim
      anında göreve erişimi yok
- [x] **VS Code eklenti iskeleti** (`editor/vscode/`): durum çubuğunda aktif/bekleyen görev
      sayısı, canlı akıştan besleniyor, kopunca yoklamaya düşüyor. Anahtar `SecretStorage`'da
      tutuluyor; ayar dosyaları depoya işlenir ve paylaşılan makinelerde okunur. Eklenti görev
      açmıyor — ikinci bir yazma yolu, aynı işin iki yerden farklı raporlanması olurdu
- [x] **Cursor / Windsurf / OpenAI / Gemini adaptörleri** (`scripts/adapters/`): bağımlılıksız
      Python istemcisi (bağlam yöneticisi, token okuma, hata yakalama) ve komut sarmalayıcısı.
      Cursor ile Windsurf'ün olay hook'u yok ama ikisi de komut çalıştırıyor; sarmalayıcı
      çıkış kodunu göreve çeviriyor. Kabuk tarafında JSON kaçışı `python3`e bırakılmıyordu:
      Windows'ta o ad Mağaza kısayoluna çözülüp sessizce boş çıktı veriyor ve gövde tırnaksız
      kalıyordu

---

## Sprint 8 — Çok Kullanıcı  ✅ TAMAMLANDI

Çıktı: aynı kurulumu birden fazla kişi kullanabilir ve kimse kimsenin verisini göremez.

- [x] `IOwnedEntity` + `OwnerUserId`: görev, API anahtarı, bildirim kanalı ve bildirim
      kaydı sahibini taşıyor
- [x] Yalıtım EF Core global sorgu filtresiyle modele bağlandı, depolara tek tek
      yazılmadı — bir sorguda unutulması mümkün değil. Filtreyi atlaması gereken üç yer
      (`GetByHashAsync`, kanal okuması, arka plan servisleri) `IgnoreQueryFilters` ile
      açıkça işaretli
- [x] Sahip damgası `SaveChanges` içinde merkezî: yeni kayıt isteğin kullanıcısına yazılır
- [x] API anahtarı bir kullanıcıya bağlı; anahtarla açılan görev sahibinin panelinde çıkar
- [x] Kullanıcı/rol modeli (`Admin` / `Member`) + `/api/users` uç noktaları ve panel ekranı.
      Rol her istekte veritabanından okunuyor — çerezdeki eski talep yönetici bırakmıyor
- [x] Yönetici kendi hesabını pasife alamaz ve kendi rolünü kaldıramaz; tek yöneticili
      kurulum kilitlenemesin
- [x] Pasife alınan hesabın API anahtarları da doğrulamayı geçemez
- [x] `ExternalId` benzersizliği sahip başına: iki kullanıcının agent'ı aynı oturum
      kimliğini üretirse birbirinin görevini devralmıyor
- [x] Migration mevcut kayıtları ilk kullanıcıya bağlıyor ve onu yönetici yapıyor
- [x] Dokuz tümleşik yalıtım testi (`OwnershipTests`)

**Kullanıcısız kip korundu:** yerel ve taşınabilir kurulumda hiç kullanıcı tanımlanmaz,
`OwnerUserId` boş kalır ve filtre hiç uygulanmaz. Taşınabilir exe giriş ekranı görmeden
eskisi gibi çalışıyor.

**Sprint 8 sonrası eklendi — açık kayıt ve e-posta ile parola sıfırlama:**

- [x] `POST /api/auth/register`: giriş ekranındaki **Kayıt ol** sekmesi. Açılan hesap her
      zaman `Member`; istekte rol alanı yok, kimse kendini yönetici yapamıyor.
      `Security:AllowRegistration` ile kapatılabilir, IP başına dakikada 10 deneme sınırı var
- [x] `PasswordResetToken` + `forgot-password` / `reset-password`. Belirteç veritabanına
      yalnızca SHA-256 özetiyle giriyor, tek kullanımlık ve varsayılan 60 dakika geçerli;
      yeni bağlantı istemek öncekini geçersiz kılıyor
- [x] Bilinmeyen adres de `204` alıyor — farklı davranmak uç noktayı "bu e-posta kayıtlı mı"
      sorgusuna çevirirdi
- [x] İki gönderim yolu: Brevo HTTPS API (`Email:ApiKey` doluysa) ve SMTP (MailKit).
      API yolu zorunlu oldu — Render'ın ücretsiz katmanı giden 25/465/587 portlarını
      kapatıyor ve SMTP denemesi yanıtsız kalıp paneli "gönderiliyor"da asıyordu.
      Yapılandırılmamışsa panel "Parolamı unuttum" bağlantısını hiç göstermiyor
- [x] Sıfırlama bağlantısının adresi yapılandırmadan okunuyor (`Email:AppBaseUrl`), isteğin
      `Host` başlığından değil: sahte başlıkla tetiklenen bir sıfırlama, kullanıcıyı
      saldırganın adresine götürürdü

**Hesap silme yok.** Kullanıcı silinseydi ona ait görevler ya birlikte gider ya da
sahipsiz kalıp hiçbir hesaba görünmezdi. Erişim kesme yolu hesabı pasife almaktır.

**Bilinen sınır:** rol yalnızca kullanıcı yönetimine erişimi belirliyor; yönetici de
başkasının görevlerini göremiyor. Ortak (takım) görünümü istenirse ayrı bir iş.

---

## Sprint 9 — Veri Yönetimi  ✅ TAMAMLANDI

Sprint 8'in kapsam dışında bıraktıkları:

- [x] Kullanıcı başına bildirim kanalı ayarı — kanal sahipli ve yeni kullanıcı kendi ntfy
      konusunu Bildirimler ekranındaki **Yeni Kanal** düğmesiyle kuruyor
- [x] Veri saklama politikası: `DataRetentionService` bitmiş görevleri `Retention:TaskDays`,
      bildirim kayıtlarını `Retention:NotificationDays` sonrasında siliyor. Silme yalnızca
      bitmiş görevleri kapsıyor (`CompletedAt` damgalı) — çalışan iş yaşına bakılmadan
      korunuyor. Görevle birlikte günlükleri ve durum geçmişi cascade gidiyor; bildirim
      kaydının `TaskRunId` alanı boşalıyor ve kayıt kendi süresini bekliyor. Tur başına
      `Retention:BatchSize` tavanı var: bir yılın birikmiş verisini tek işlemde silmek
      SQLite'ı uzun süre kilitlerdi
- [x] Yedekleme: `DatabaseBackupService` SQLite anlık görüntüsünü `VACUUM INTO` ile alır —
      motor kaynağı okurken kilidi kendi yönetiyor, dolayısıyla uygulama çalışırken alınan
      yedek yarım işlem içermiyor. Dosyayı düz kopyalamak bunu vermezdi: WAL'daki henüz
      birleşmemiş sayfalar kopyanın dışında kalır ve yedek bozuk açılırdı. Günde bir tur
      (`Backup:IntervalHours`), son 7 dosya saklanıyor, `POST /api/backups` ile elle de
      alınıyor. Uç noktalar `Admin` yetkisi ister — yedek, parola ve anahtar özetleri dâhil
      veritabanının tamamıdır. İndirme adı listeden doğrulanıyor: yol birleştirmesi doğrudan
      yapılsaydı `../` ile dizin dışındaki bir dosya okunabilirdi.
      **PostgreSQL'de bilinçli olarak desteklenmiyor** — ağın öbür ucundaki yönetilen
      sunucunun anlık görüntüsü sağlayıcının işi; "yedek aldım" demek olmayan bir güvenceyi
      varmış gibi göstermek olurdu, uç nokta orada 400 döner
- [x] Yerel geliştirme için docker-compose: API + panel tek kapsayıcıda, yanında PostgreSQL.
      `depends_on: service_healthy` şart — veritabanı sorgu kabul etmeden başlayan API
      migration adımında ölüyordu. Gizli değerler `.env`den, verilmezse zayıf ve tahmin
      edilebilir geliştirme varsayılanlarından okunuyor (yığın yalnızca localhost'a bağlı)

---

## Sprint 10 — Metrik ve Analitik  ✅ TAMAMLANDI

- [x] Prometheus exporter (`GET /metrics`) + içe aktarılabilir Grafana panosu
      ([docs/grafana/atn-dashboard.json](grafana/atn-dashboard.json)). Sayaçlar panelin
      okuduğu istatistiklerin aynısı — ikinci bir hesap yolu açılsaydı grafik ile panel
      birbirini yalanlardı. Uç nokta anonim değil: sayılar kurulumun iş hacmini gösteriyor,
      kazıyıcı `X-Api-Key` ile geliyor ve dönen değerler anahtarın sahibine ait
      (kayıt yalıtımı burada da geçerli). Sayı biçimi her zaman değişmez kültürle yazılıyor;
      Türkçe yerelde virgüllü ondalık Prometheus'a satırı çöp olarak okuturdu
- [x] **Token takibi öne alındı (Sprint 3 sonrası):** Claude Code hook'u oturum kaydından
      (`transcript_path`) tüketimi okuyup göreve yazıyor; her görev bitiminde bildirime
      `Token: <görev> · Bugün <x> · 7 gün <y>` satırı düşüyor. Panelde de kutu var
- [x] **Maliyet (USD) raporu:** model başına fiyat tablosu `ModelPricingOptions` içinde
      yerleşik geliyor (`Pricing:Models` ile ezilebilir). Önbellek kalemleri girdi fiyatının
      çarpanı: yazma 1.25, okuma 0.10. Fiyat model başına farklı olduğu için toplam tek
      kalemden değil, `GetTokenUsageByModelAsync` kırılımından hesaplanıyor. Panelde token
      kutusunda bugün/7 gün maliyeti, görev detayında görev başına maliyet çıkıyor.
      Çağıran maliyet bildirmezse sunucu token'lardan türetiyor — agent'ların çoğu fiyat
      tablosunu bilmiyor. Modeli tabloda olmayan görevler toplama katılmıyor ve panelde
      "fiyatlanmadı" olarak ayrıca sayılıyor; bilinmeyen bir modeli rastgele fiyatla
      toplamak raporu sessizce yanlış yapardı
- [x] Başarı oranı trendi, ortalama görev süresi, en sık hata sınıflandırması:
      `GET /api/dashboard/analytics?days=14` ve panelde **Trend ve Hata Analizi** kutusu.
      Kovalar UTC gün başına hizalı ve görev olmayan günler de sıfırla listede — eksik kovayı
      grafik "veri yok" diye değil, önceki günle birleşmiş bir çizgi olarak çizerdi.
      Gruplama ve sınıflandırma uygulama katmanında yapılıyor: gün gruplaması ve metin
      normalleştirmesi sağlayıcıya göre değişen SQL üretir, iki veritabanında farklı sonuç
      veren bir rapor ise rapor değildir. Hata imzası ham metin değil — aynı hata her koşuda
      farklı yol, satır ve kimlik taşıdığı için ham metinle gruplayan liste tek seferlik
      satırlarla dolardı; imza istisna tipine (ad alanı düşürülerek) indirgeniyor
