# AI Task Notifier — Mimari

## 1. Amaç ve Tasarım Kısıtı

Claude Code (ve ileride diğer AI agent'lar) uzun süren görev çalıştırır. Sistem bu görevlerin
yaşam döngüsünü kayıt altına alır, durum değişimlerinde bildirim kanallarına push eder.

Tasarımı yönlendiren üç kısıt:

1. **Agent tarafı aptal olmalı.** Claude'un tek `curl` ile task açıp durum güncelleyebilmesi gerek.
   Karmaşıklık server'da kalır, client'ta değil.
2. **Bildirim gönderimi istek yolunu bloklamamalı.** `POST /status` 20 ms dönmeli; ntfy 3 saniye
   sürerse bu agent'ı bekletmemeli. Bu yüzden outbox + background dispatcher.
3. **Provider eklemek tek class olmalı.** `INotificationProvider` implement et, DI'a kaydet, bitti.

## 2. Katmanlar (Clean Architecture)

```
┌──────────────────────────────────────────────────────────┐
│  Api            Minimal API endpoints, middleware,       │
│                 auth handler, Serilog, Swagger, DI kökü  │
├──────────────────────────────────────────────────────────┤
│  Infrastructure EF Core (SQLite), repository impl,       │
│                 ntfy provider, dispatcher, hasher, clock │
├──────────────────────────────────────────────────────────┤
│  Application    Use-case servisleri, DTO/contract,       │
│                 FluentValidation, abstraction interface  │
├──────────────────────────────────────────────────────────┤
│  Domain         Entity, enum, domain event, domain kural │
│                 — hiçbir dış paket referansı yok         │
└──────────────────────────────────────────────────────────┘
```

Bağımlılık yönü tek yönlü: `Api → Infrastructure → Application → Domain`.
`Application` içindeki interface'ler `Infrastructure`'da implement edilir (Dependency Inversion).
`Domain` projesinin `.csproj`'unda **sıfır** PackageReference var — bu kural bilinçli.

### Neden Application ayrı katman?
Controller'a iş kuralı yazmamak için. `TaskRunService.UpdateStatusAsync` bir use-case'tir; ileride
aynı use-case SignalR hub'ından, bir gRPC endpoint'inden veya bir CLI'dan da çağrılabilir.

## 3. Domain Modeli

| Entity | Rol |
|---|---|
| `TaskRun` | Ana aggregate root. Görevin tüm yaşam döngüsü, metadata, sonuç. |
| `TaskLog` | Göreve bağlı zaman damgalı log satırı. |
| `TaskStatusHistory` | Her status geçişi ayrı satır — süre analitiği ve audit için. |
| `NotificationRecord` | Outbox + gönderim kaydı. Retry sayacı, hata mesajı, durum. |
| `NotificationChannelConfig` | Provider yapılandırması (ntfy topic, server URL, auth). |
| `ApiKey` | Hash'lenmiş API anahtarı, scope, son kullanım, revoke. |
| `User` | Panel hesabı: e-posta, PBKDF2 türetmesi, rol, kilit sayacı. |
| `AuditLog` | Kim, ne zaman, neyi değiştirdi. |

`TaskRun`, `ApiKey`, `NotificationChannelConfig` ve `NotificationRecord` ayrıca
`IOwnedEntity` uygular — sahiplik yalıtımının dayandığı alan budur (bkz. §5).

### TaskStatus state machine

```
                 ┌──────────► Cancelled
                 │
Pending ─► Running ─► Waiting ─┐
             │  ▲              │
             │  └──────────────┘
             ├─► BuildRunning ─┐
             ├─► TestsRunning ─┤
             │                 │
             ▼                 ▼
        Succeeded          Failed / TimedOut
```

`Succeeded | Failed | Cancelled | TimedOut` **terminal** durumdur; terminal'den çıkış yok.
Kural `TaskStatusRules.CanTransition` içinde, Domain'de tutulur — Application'a sızdırılmaz.

**Terminal'e geçişte** `CompletedAt` set edilir, `Duration` hesaplanır ve bildirim tetiklenir.

## 4. Bildirim Akışı (Outbox Pattern)

```
POST /api/tasks/{id}/status
        │
        ├─ TaskRun.ApplyStatus()          (domain kural)
        ├─ TaskStatusHistory kaydı
        ├─ NotificationRecord (Pending)   ── aynı transaction, aynı SaveChanges
        └─ 200 OK  ◄── agent burada serbest kalır (~20ms)

NotificationDispatcherHostedService (BackgroundService, 2 sn polling)
        │
        ├─ Pending kayıtları çek (batch)
        ├─ INotificationProviderResolver → kanal için provider bul
        ├─ provider.SendAsync(message, ct)
        ├─ başarı → Sent | hata → RetryCount++, exponential backoff
        └─ 5. denemede → Failed, hata mesajı saklanır
```

**Neden fire-and-forget `Task.Run` değil?** Uygulama restart'ında bildirim kaybolur. Outbox ile
kayıt DB'de durur, dispatcher ayağa kalkınca kaldığı yerden devam eder. Ayrıca retry ve
görünürlük (dashboard'da "5 bildirim başarısız") bedava gelir.

**Neden kuyruk (RabbitMQ/Redis) yok?** Tek kullanıcı, günde birkaç yüz bildirim. SQLite polling
yeterli ve sıfır operasyonel yük getiriyor. Interface (`INotificationQueue`) arkasında olduğu için
gerekirse değişir.

### Zaman Aşımı Gözcüsü

Bir agent çökerse görevi sonsuza dek "çalışıyor" görünür ve kullanıcı **hiçbir zaman**
bildirim almaz. Sessizce kaybolan görev, yanlış bildirimden daha kötüdür; bu yüzden
`TaskTimeoutWatcherService` her dakika aktif görevleri tarar:

```
son yaşam sinyali + tolerans < şimdi  →  TimedOut  →  bildirim
```

Yaşam sinyalini durum güncellemesi ve log yazımı tazeler. Tolerans görev başına
`timeoutMinutes` ile verilebilir (`0` = kapalı); verilmezse
`Tasks:Monitoring:DefaultTimeoutMinutes` geçerlidir. Claude Code görevleri 720 (12 saat)
kullanır: uzun işler yarıda kesilmesin, çöken oturumun görevi de açık kalmasın.

Toleransı ne olursa olsun `Tasks:Monitoring:AbandonAfterDays` (7) gün sessiz kalan görev
terk edilmiş sayılır: `Cancelled` olur, bitiş zamanı son sinyalidir ve bildirim gitmez.

Eşik filtresi bellekte uygulanır: her görevin kendi toleransı olabildiği için tek bir SQL
karşılaştırması yetmez, aktif görev sayısı da doğası gereği küçüktür.

### Provider Pattern

```csharp
public interface INotificationProvider
{
    NotificationChannel Channel { get; }
    Task<NotificationResult> SendAsync(NotificationMessage message, CancellationToken ct);
}
```

Yeni kanal eklemek = 1 class + 1 DI satırı. `INotificationProviderResolver` DI'daki tüm
provider'ları `Channel`'a göre indeksler. Telegram/Discord/Slack Sprint 4'te tam bu şekilde gelecek.

## 5. Güvenlik

| Katman | Mekanizma |
|---|---|
| Kimlik | `X-Api-Key` header → `AuthenticationHandler` → Claims Principal |
| Anahtar saklama | Ham anahtar **hiç** saklanmaz. SHA-256 hash + `atn_` prefix + son 4 hane gösterim. |
| Yetki | `ApiKeyScope` flags: `TaskWrite`, `TaskRead`, `Admin` |
| Rate limit | ASP.NET Core built-in fixed window, API key partition bazlı |
| Validation | FluentValidation, endpoint filter ile otomatik 422 |
| Hata | `IExceptionHandler` → RFC 7807 ProblemDetails, stack trace prod'da sızmaz |
| Audit | Mutating endpoint'ler `AuditLog`'a yazar |

Bootstrap sorunu: ilk API key nasıl gelir? `appsettings`'teki `Security:BootstrapApiKey` ilk
migration'da seed edilir; boşsa uygulama üretir ve **bir kez** console'a Serilog ile basar.

### Veri yalıtımı (sahiplik)

Kayıtlar `IOwnedEntity.OwnerUserId` taşır ve **filtre depo sorgularına değil modele**
bağlıdır: `AppDbContext.OnModelCreating` her sahipli varlığa global sorgu filtresi kurar.
Depoya yeni bir sorgu eklerken yalıtımı hatırlamak gerekmez — unutmak mümkün değildir.

```
İstek → şema (anahtar | çerez) → atn:userid talebi
      → ICurrentActor.UserId → AppDbContext.CurrentUserId
      → her sorguya: OwnerUserId = @currentUser
```

Sahip, yeni kayıtlara `SaveChanges` içinde merkezî olarak damgalanır (`StampOwner`),
tıpkı zaman damgaları gibi.

Filtreyi bilinçli olarak atlayan üç yer var, üçü de `IgnoreQueryFilters` ile açık:

| Yer | Neden |
|---|---|
| `ApiKeyRepository.GetByHashAsync` | Sorgunun kendisi kimlik doğrulaması; kullanıcı henüz belli değil. |
| `GetEnabledForOwnerAsync` | Sahibi çağıran değil, görevin kendisi verir — arka plan servisleri için. |
| Arka plan servisleri | HTTP bağlamı yok, `UserId` null; filtre zaten devre dışı. |

`TaskLog` ve `TaskStatusHistory` filtre almaz: onlara yalnızca görev kimliğiyle erişilir
ve görev sorgusu zaten filtrelidir, yani başkasının görev kimliği hiç ele geçmez.

**Kullanıcısız kip:** `UserId` null ise filtre uygulanmaz. Yerel ve taşınabilir kurulum
budur; panel zaten yalnızca localhost'tan erişilir.

**Rol** (`Admin` / `Member`) yalnızca `/api/users` erişimini belirler; veri her rolde
sahibine kilitlidir. Rol her istekte veritabanından okunur (`AdminOnlyFilter`) — çerez
14 gün yaşıyor, rolü elinden alınan kullanıcı oturumu düşene kadar yönetici kalmasın.

## 6. Veri Erişimi

- `IRepository<T>` generic CRUD + `ITaskRunRepository` gibi özelleşmiş sorgular.
- `IUnitOfWork.SaveChangesAsync` — birden fazla repository tek transaction'da commit olur.
- Okuma tarafında (dashboard, listeler) `AsNoTracking()` + projection; entity dışarı sızmaz, DTO döner.
- Tüm async metodlar `CancellationToken` alır.

### SQLite → PostgreSQL geçişi
- Provider-spesifik hiçbir SQL yazılmıyor; sadece LINQ.
- `Guid` PK, `DateTimeOffset` (UTC) zaman tipi — her iki provider'da da temiz eşlenir.
- Migration'lar provider bazlı ayrı klasörde: `Migrations/Sqlite`, ileride `Migrations/Npgsql`.
- `Persistence:Provider` config anahtarı ile `UseSqlite`/`UseNpgsql` seçilir.

## 7. Klasör Yapısı

```
AI Agent Notification Hub/
├─ docs/
│  ├─ ARCHITECTURE.md          bu dosya
│  ├─ ROADMAP.md               sprint planı
│  └─ API.md                   endpoint referansı (Sprint 1 sonu)
├─ backend/
│  ├─ AiTaskNotifier.sln
│  ├─ Directory.Build.props    ortak derleme ayarı (nullable, warnaserror, doc)
│  ├─ Directory.Packages.props merkezi paket versiyonu
│  ├─ src/
│  │  ├─ AiTaskNotifier.Domain/
│  │  │  ├─ Common/            BaseEntity, IAuditableEntity
│  │  │  ├─ Entities/          TaskRun, TaskLog, ApiKey, ...
│  │  │  ├─ Enums/             TaskRunStatus, NotificationChannel, ...
│  │  │  └─ Rules/             TaskStatusRules
│  │  ├─ AiTaskNotifier.Application/
│  │  │  ├─ Abstractions/      Persistence/, Notifications/, Security/, Time/
│  │  │  ├─ Contracts/         Tasks/, Dashboard/, Notifications/, Common/
│  │  │  ├─ Features/          TaskRuns/, Dashboard/, Notifications/
│  │  │  ├─ Mapping/           entity → DTO extension
│  │  │  └─ Validation/        FluentValidation validator'ları
│  │  ├─ AiTaskNotifier.Infrastructure/
│  │  │  ├─ Persistence/       AppDbContext, Configurations/, Repositories/, Migrations/
│  │  │  ├─ Notifications/     NtfyNotificationProvider, Dispatcher, Resolver
│  │  │  │  ├─ Fcm/            mobil uygulamaya Firebase (HTTP v1) gönderimi
│  │  │  │  └─ Git/            GitHub/GitLab PR yorum sağlayıcıları
│  │  │  ├─ Maintenance/       DataRetentionService, DatabaseBackupService + zamanlayıcı
│  │  │  ├─ Realtime/          TaskEventStream (bellek içi SSE yayını)
│  │  │  ├─ Monitoring/        TaskTimeoutWatcherService
│  │  │  ├─ Security/          ApiKeyHasher, AuditRecorder
│  │  │  └─ Time/              SystemDateTimeProvider
│  │  ├─ AiTaskNotifier.Migrations.Postgres/
│  │  │  └─ Migrations/        PostgreSQL migration seti (SQLite'tan ayrı derleme)
│  │  └─ AiTaskNotifier.Api/
│  │     ├─ Endpoints/         TaskEndpoints, DashboardEndpoints, BackupEndpoints, MetricsEndpoints, ...
│  │     ├─ Middleware/        GlobalExceptionHandler, RequestLogging
│  │     ├─ Authentication/    ApiKeyAuthenticationHandler, oturum çerezi şeması
│  │     └─ Extensions/        service registration
│  └─ tests/
│     ├─ AiTaskNotifier.Domain.Tests/
│     ├─ AiTaskNotifier.Application.Tests/
│     └─ AiTaskNotifier.IntegrationTests/   WebApplicationFactory + gerçek SQLite
├─ scripts/
│  ├─ atn.ps1 / atn.sh         komut satırı yardımcısı
│  ├─ build-portable.ps1       taşınabilir tek dosya yayımı (Sprint 4)
│  ├─ claude/                  Claude Code hook köprüsü
│  ├─ adapters/                Cursor/Windsurf sarmalayıcısı + Python istemcisi (Sprint 7)
│  └─ service/                 oturum açılışında başlatan Görev Zamanlayıcı kurulumu
├─ editor/vscode/              VS Code eklentisi (Sprint 7)
├─ web/                        React + Vite (Sprint 3)
├─ mobile/                     Flutter Android uygulaması (Sprint 6)
├─ Dockerfile                  panel + API tek kapsayıcıda (Sprint 5)
├─ docker-compose.yml          yerel yığın: API + PostgreSQL (Sprint 9)
└─ render.yaml                 Render Blueprint (Sprint 5)
```

### Kimlik doğrulama akışı

İki şema yan yana çalışır ve bir seçici (policy scheme) hangisinin kullanılacağına isteğe
bakarak karar verir:

```
istek ──> X-Api-Key başlığı var mı?
             ├─ evet ──> ApiKey şeması ──> anahtarın kapsam talepleri
             └─ hayır ─> Session şeması ──> oturum çerezi ──> tüm kapsam talepleri
                                                    │
                            yetki politikaları her ikisini de kabul eder
```

Seçici olmasaydı panel oturumu `HttpContext.User`'a hiç yansımaz, denetim kaydı da
isteği yapanı göremezdi. `/api/auth/me` gibi "kim oturum açtı" soruları yalnızca çerez
şemasını kabul eder; API anahtarı o politikayı geçemez.

Panel derlemesi yayım sırasında `AiTaskNotifier.Api/wwwroot` altına kopyalanır ve
`EmbeddedResource` olarak derlemeye girer. Uygulama açılışta önce gömülü kaynağı,
bulamazsa exe'nin yanındaki fiziksel `wwwroot` klasörünü dener; ikisi de yoksa panel
servis edilmez; Swagger açıksa kök adres `/swagger`'a yönlenir, kapalıysa yönlendirme
kurulmaz.

### Tümleşik testlerde neden gerçek SQLite dosyası?

Bellek içi sağlayıcı, LINQ'in gerçekten SQL'e çevrilebildiğini doğrulamaz. Sprint 2'de
tam bu sınıftan iki hata yakalandı: SQLite'ta `DateTimeOffset` karşılaştırmasının
çevrilememesi ve istemci tarafında üretilen Guid anahtarların yeni alt kayıtları
`Modified` işaretlemesi. İkisi de bellek içi sağlayıcıda görünmezdi.

## 8. Teknoloji Kararları — Gerekçe

| Karar | Neden | Alternatif neden değil |
|---|---|---|
| **Minimal API** (controller değil) | Endpoint modülleri katman katman gruplanıyor, boilerplate az, filter pipeline yeterli | MVC controller: bu ölçekte fazladan tören |
| **Manuel mapping** (AutoMapper değil) | Explicit, compile-time güvenli, debug edilebilir | AutoMapper: runtime hata, reflection maliyeti, bu ölçekte gereksiz |
| **Servis sınıfı** (MediatR değil) | Katman zaten ayrı; MediatR indirection ekliyor, karşılığında pipeline behavior veriyor — şu an ihtiyaç yok | MediatR: 30+ use-case olunca yeniden değerlendir |
| **Outbox + hosted service** | Restart'a dayanıklı, retry'lı, gözlemlenebilir | Fire-and-forget: bildirim kaybı riski |
| **SHA-256 API key hash** | Anahtar yüksek entropili random (bcrypt'in yavaşlığı brute-force'a karşı gereksiz burada) | Plaintext: DB sızarsa tüm anahtarlar açık |
| **Central Package Management** | Versiyon çakışması tek dosyada çözülür | Her csproj'da ayrı versiyon: sürüklenme |
| **DateTimeOffset UTC** | Makine saat dilimi farkı bildirim zamanını bozmasın | DateTime: kayıt/okuma arasında TZ belirsizliği |
| **`IDateTimeProvider`** | Süre hesabı test edilebilir olsun | `DateTime.UtcNow`: unit test'te zaman dondurulamaz |
| **net9.0 target** | Kullanıcı isteği + runtime 9.0.18 kurulu; SDK 10 net9.0 build ediyor | net10.0: istenmedi |

## 9. Gözlemlenebilirlik

- **Serilog**: console (dev, template'li) + rolling file (`logs/atn-.log`, 7 gün).
- **Enrichment**: `TaskRunId` ve `CorrelationId` log scope'una girer — bir görevin tüm satırları
  tek grep'le çıkar.
- **Health check**: `/health` (liveness) ve `/health/ready` (DB + dispatcher durumu).
- Sprint 8'de Prometheus exporter aynı health altyapısına takılır.
