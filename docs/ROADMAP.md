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

**Bilinen sınır:** tek kullanıcı varsayımı. İkinci kullanıcı tanımlanırsa aynı görevleri
görür; kayıt başına sahiplik alanı eklenmedi.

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

## Sprint 6 — Flutter Mobil

Çıktı: cepte native uygulama.

- Material 3, dark-first, Riverpod, Dio + interceptor
- API key ile login, secure storage
- Dashboard, task list, task detail, notification geçmişi
- ntfy topic subscribe ile canlı push
- Pull-to-refresh, offline cache

---

## Sprint 7 — Canlı Takip + Entegrasyonlar

- SignalR hub: web ve mobilde canlı status akışı (polling ölür)
- GitHub / GitLab entegrasyonu (commit → task linki, PR yorumu)
- VS Code extension iskeleti
- Cursor / Windsurf / OpenAI Agent / Gemini adapter'ları

---

## Sprint 8 — Çok Kullanıcı + Veri Yönetimi

Sprint 5'te kimlik doğrulama, PostgreSQL ve dağıtım geldi; kalanlar:

- Kayıt başına sahiplik alanı ve kullanıcı/rol modeli — şu an tek kullanıcı varsayımı var
- Kullanıcı başına bildirim kanalı ayarı
- Yedekleme ve veri saklama politikası (N günden eski task purge)
- Yerel geliştirme için docker-compose (api + postgres)

---

## Sprint 9 — Metrik ve Analitik

- Prometheus exporter, Grafana dashboard
- [x] **Token takibi öne alındı (Sprint 3 sonrası):** Claude Code hook'u oturum kaydından
      (`transcript_path`) tüketimi okuyup göreve yazıyor; her görev bitiminde bildirime
      `Token: <görev>` ve `Bugün: <x> · 7 gün: <y>` satırları düşüyor. Panelde de kutu var
- Maliyet (USD) raporu — token sayıları var, fiyatlandırma tablosu yok. Model başına
  girdi/çıktı/önbellek fiyatı tanımlanınca hesaplanabilir
- Başarı oranı trendi, ortalama görev süresi, en sık hata sınıflandırması
