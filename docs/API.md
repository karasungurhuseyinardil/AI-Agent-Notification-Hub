# API Referansı

Taban adres: `http://localhost:5130` · Swagger UI: `/swagger` ·
Hazır istekler: [bruno/](bruno/) (Bruno ile açın, `environments/Local.bru` içine anahtarınızı yazın)

Tüm uç noktalar kimlik ister (`/health`, `/health/ready`, `/api/meta`, `/api/auth/status`,
`/api/auth/login` hariç). İki yol kabul edilir:

- **`X-Api-Key` başlığı** — agent'lar, hook'lar ve `atn` CLI'ı bunu kullanır.
- **Oturum çerezi** — yönetim paneli girişten sonra bunu taşır.

Sunucu hangisinin kullanılacağına isteğe bakarak karar verir: `X-Api-Key` varsa anahtar
şeması, yoksa çerez şeması çalışır.

Enum'lar metin olarak gönderilip alınır. Durum adları **harf büyüklüğü ve ayırıcı toleranslıdır**:
`tests_running`, `TestsRunning`, `TESTS RUNNING` aynı değere çözülür.

**Veri yalıtımı:** her kayıt bir kullanıcıya aittir ve yanıtlar yalnızca isteğin sahibine
ait satırları içerir. Anahtarla gelen isteklerde sahip, anahtarın sahibidir. Başkasının
kaydına kimliğiyle erişmeye çalışmak `404` döner — `403` dönmek, kaydın var olduğunu
söylerdi. Kullanıcı tanımlanmamış kurulumda (yerel, taşınabilir) yalıtım uygulanmaz.

---

## Yetkiler

| Yetki | Kapsam |
|---|---|
| `TaskRead` | Görev, log, istatistik, bildirim geçmişi okuma |
| `TaskWrite` | Görev oluşturma, güncelleme, log yazma |
| `NotificationSend` | Serbest bildirim gönderme, sağlayıcı testi |
| `Admin` | Anahtar ve kanal yönetimi (tüm yetkileri kapsar) |
| `Agent` | `TaskRead + TaskWrite + NotificationSend` bileşimi (yeni anahtarların varsayılanı) |

---

## Oturum

Panelin kullandığı uç noktalar. Agent'ların bunlara ihtiyacı yoktur.

### `GET /api/auth/status` — giriş gerekiyor mu
Kimlik istemez.

```jsonc
{
  "loginRequired": true,        // sunucuda kullanıcı tanımlı mı
  "signedIn": false,            // isteği yapanın geçerli oturumu var mı
  "registrationEnabled": true,  // panel "Kayıt ol" sekmesini gösterir
  "passwordResetEnabled": false // panel "Parolamı unuttum" bağlantısını gösterir
}
```

`loginRequired` false ise hiç kullanıcı tanımlanmamıştır; panel API anahtarı kipinde çalışır.

### `POST /api/auth/login` — oturum aç
Kimlik istemez · Yanıt: `200 OK` + `Set-Cookie` · Hata: `401`

```jsonc
{ "email": "siz@ornek.com", "password": "..." }
```

Yanlış parola ile kayıtsız e-posta **aynı** cevabı alır — fark, kayıtlı adresleri
taramaya yarardı. Art arda 10 hatalı denemede hesap 15 dakika kilitlenir; ayrıca IP başına
dakikada 10 deneme sınırı vardır (`429`).

### `POST /api/auth/register` — hesap aç
Kimlik istemez · Yanıt: `200 OK` + `Set-Cookie` · Hata: `400`, `422`, `429`

```jsonc
{ "email": "siz@ornek.com", "password": "en az 12 karakter", "displayName": null }
```

Açılan hesap **her zaman `Member`** rolündedir; istekte rol alanı yoktur. Kayıt başarılıysa
oturum da açılır, ayrıca giriş yapmak gerekmez. `Security:AllowRegistration` kapalıysa ya da
sistemde hiç kullanıcı yoksa (yerel/taşınabilir kurulum) `400` döner.

### `POST /api/auth/forgot-password` — sıfırlama bağlantısı iste
Kimlik istemez · Yanıt: `204` · Hata: `400` (e-posta yapılandırılmamış), `429`

```jsonc
{ "email": "siz@ornek.com" }
```

Adres kayıtlı olmasa da `204` döner — farklı davranmak, uç noktayı "bu e-posta kayıtlı mı"
sorgusuna çevirirdi. Yeni bağlantı istemek öncekini geçersiz kılar.

### `POST /api/auth/reset-password` — belirteçle parolayı değiştir
Kimlik istemez · Yanıt: `204` · Hata: `400`, `422`, `429`

```jsonc
{ "token": "e-postadaki belirteç", "newPassword": "en az 12 karakter" }
```

Belirteç tek kullanımlıktır ve varsayılan olarak 60 dakika geçerlidir
(`Email:ResetTokenLifetimeMinutes`). Geçersiz, kullanılmış ve süresi dolmuş belirteç **aynı**
hatayı alır. Başarılı sıfırlama hesabın giriş kilidini de kaldırır.

### `POST /api/auth/logout` — oturumu kapat
Kimlik istemez · Yanıt: `204`

### `GET /api/auth/me` — oturum sahibi
Yalnızca oturum çerezi kabul edilir; API anahtarı `401` alır.

```jsonc
{
  "id": "…", "email": "siz@ornek.com",
  "displayName": "Yönetici", "role": "Admin",
  "lastLoginAt": "2026-08-09T17:00:00+00:00"
}
```

### `POST /api/auth/change-password` — parola değiştir
Yalnızca oturum çerezi · Yanıt: `204` (oturum da düşürülür)

```jsonc
{ "currentPassword": "...", "newPassword": "en az 12 karakter" }
```

---

## Görevler

### `POST /api/tasks` — görev aç
Yetki: `TaskWrite` · Yanıt: `201 Created`

Zorunlu tek alan `title`. `externalId` verilirse çağrı **idempotenttir**: aynı değerle ikinci
istek yeni kayıt açmaz, mevcut görevi döner.

```jsonc
{
  "title": "Refactor",            // zorunlu
  "description": null,
  "kind": "Refactor",             // Other|Build|Refactor|Test|BugFix|CodeGeneration|Migration|Deployment|Review|Research
  "status": "Running",            // varsayılan Running
  "priority": "Default",          // Min|Low|Default|High|Urgent
  "externalId": "session-42",     // idempotency anahtarı
  "project": "AcmeStore",
  "branch": "main",
  "commitSha": "abc1234",
  "machineName": "ARDIL-PC",
  "agentName": "claude-code",
  "aiModel": "claude-opus-5",
  "promptName": "refactor-v2",
  "metadata": { "sprint": "1" },  // serbest anahtar/değer
  "timeoutMinutes": 60,           // sessizlik toleransı; 0 = zaman aşımı kapalı
  "notify": false                 // açılışta bildirim gönderilsin mi
}
```

**Olay zamanı.** Olayları biriktirip sonra yollayan istemciler `occurredAt` (ISO 8601)
verebilir; görev açma, `/status` ve `/complete` isteklerinde geçerlidir. Verilmezse isteğin
geldiği an sayılır. Gelecekteki ya da 7 günden eski değer `422` döner.

**Zaman aşımı.** Görev `timeoutMinutes` boyunca (varsayılan:
`Tasks:Monitoring:DefaultTimeoutMinutes`, 120 dk) durum güncellemesi veya log göndermezse
arka plandaki gözcü onu `TimedOut` yapar ve bildirir. Çöken bir agent'ın görevi böylece
sonsuza dek "çalışıyor" görünmez. Saatlerce sürebilen işlerde `0` verin. `0` olsa bile
`Tasks:Monitoring:AbandonAfterDays` (7) gün sessiz kalan görev bildirimsiz `Cancelled` olur.

### `POST /api/tasks/{id}/status` — durum değiştir
Yetki: `TaskWrite` · Yanıt: `200` · Kural dışı geçişte `409`

```jsonc
{
  "status": "tests_running",   // zorunlu
  "message": "38 test çalışıyor",
  "errorMessage": null,
  "notify": null               // true: zorla gönder, false: hiç gönderme, null: kanal kuralı
}
```

`message` verilirse aynı zamanda log satırı olarak yazılır ve yaşam sinyali tazelenir.

**Durum makinesi:** terminal durumlardan (`Succeeded`, `Failed`, `Cancelled`, `TimedOut`)
çıkış yoktur; `Pending`'e geri dönülemez; aynı duruma geçiş idempotenttir.
Varsayılan bildirim kuralı: yalnızca terminal durumlarda gönderilir.

### `POST /api/tasks/{id}/complete` — görevi bitir
Yetki: `TaskWrite` · Bildirim varsayılan olarak **gönderilir**.

```jsonc
{
  "success": true,             // false ise görev Failed olur
  "summary": "Tüm testler geçti",
  "errorMessage": null,
  "errorFile": "CustomerService.cs",
  "errorLine": 284,
  "changedFileCount": 12,
  "testsPassed": 38,
  "testsTotal": 38,
  "inputTokens": 120000,
  "outputTokens": 8000,
  "cacheCreationTokens": 45000,   // önbelleğe yazılan girdi
  "cacheReadTokens": 3100000,     // önbellekten okunan girdi
  "costUsd": 1.42,
  "notify": null
}
```

Token alanları isteğe bağlıdır ve gönderilmezse mevcut değere dokunulmaz. Görevin
`totalTokens` alanı dört kalemin toplamıdır ve yanıtta hesaplanmış gelir. Terminal
durumdaki bildirim metnine hem görevin tüketimi hem günlük/haftalık toplam eklenir;
toplamlar `GET /api/dashboard/stats` içindeki `tokenUsage` ile aynı kaynaktan gelir.

### `POST /api/tasks/{id}/cancel` — iptal
`{ "reason": "kullanıcı durdurdu", "notify": null }`

### `PATCH /api/tasks/{id}` — bağlam/sayaç güncelle
Yalnızca gönderilen alanlar değişir; `null` alanlara dokunulmaz. Bildirim üretmez.

### `DELETE /api/tasks/{id}` — kalıcı sil
Yetki: `TaskWrite` · Yanıt: `204`, kayıt yoksa `404`

Görevle birlikte log satırları, durum geçmişi **ve göreve ait tüm bildirim kayıtları** gider.
Henüz gönderilmemiş bildirimler outbox'tan silindiği için telefona hiç ulaşmaz.

> Telefona **daha önce düşmüş** bir bildirim uzaktan geri alınamaz — ntfy yalnızca
> zamanlanmış (gecikmeli) mesajın iptalini destekler, teslim edilmiş bildirimi silmeyi değil.

Çalışan bir görev için silmek yerine önce `/cancel` tercih edilir.

### `POST /api/tasks/{id}/logs` — log ekle
Yetki: `TaskWrite` · Yanıt: `201`
`{ "message": "dotnet build tamamlandı", "level": "Information", "source": "dotnet" }`

### `GET /api/tasks` — liste
Yetki: `TaskRead`

| Parametre | Örnek |
|---|---|
| `status` | `Succeeded` |
| `kind` | `Build` |
| `project`, `branch`, `agentName` | `AcmeStore` |
| `externalId` | tam eşleşme; benzersiz olduğu için en çok bir sonuç döner |
| `onlyActive` | `true` — yalnızca çalışanlar |
| `from`, `to` | ISO-8601 tarih |
| `search` | başlık/açıklama/hata mesajında arar |
| `page`, `pageSize` | varsayılan `1` / `25`, en fazla `200` |

Yanıt: `{ items, page, pageSize, totalCount, totalPages, hasNextPage, hasPreviousPage }`

### `GET /api/tasks/{id}` — ayrıntı
Tüm alanlar + `statusHistory` (her geçiş ve o durumda geçen süre).

Görev `metadata.repositoryUrl` taşıyorsa yanıt ayrıca `repositoryUrl`, `commitUrl`,
`branchUrl` ve — `metadata.pullRequestNumber` varsa — `pullRequestUrl` içerir. Bu alanlar
saklanmaz, uzak adresten hesaplanır; SSH (`git@github.com:sahip/depo.git`) ve HTTPS biçimleri
kabul edilir. Sunucu tanınmıyorsa yalnızca `repositoryUrl` döner.

### `GET /api/tasks/{id}/logs?limit=500` — loglar

### `GET /api/tasks/stream` — canlı akış (SSE)
Yetki: `TaskRead` · Yanıt: `text/event-stream`, bağlantı kapanana kadar açık kalır.

Panel bu akışı dinlerken sayaçları saniyede bir yoklamak zorunda kalmaz. Her veri çerçevesi
bir görev değişikliği taşır:

```
data: {"type":"updated","taskRunId":"…","ownerUserId":null,"task":{…},"at":"2026-08-14T20:31:00+00:00"}

: ping
```

- `type`: `created` | `updated` | `deleted`. Silmede `task` boştur — istemcinin ihtiyacı
  olan tek şey listeden düşüreceği kimliktir.
- `task` alanı görev özetidir; `GET /api/tasks` listesindeki kayıtla aynı şekle sahiptir.
- `: ping` satırı 20 saniyede bir gelen kalp atışıdır: sessiz bağlantıyı kapatan vekilleri
  engeller ve istemcinin kopuşu fark etmesini sağlar.
- Akış yalnızca isteği yapan kullanıcının görevlerini taşır; kayıt yalıtımı burada da geçerli.
- Yayın bellek içidir ve tek süreç kapsar: kopan istemci aradaki olayları kaçırır ve
  yeniden bağlandığında listeyi baştan okur.

Hız sınırı uygulanmaz — bu, saatlerce açık kalan tek bir istektir; sınır ise istek sayısını
sayar.

`EventSource` yerine `fetch` ile okumak gerekir: tarayıcının `EventSource` API'si isteğe
`X-Api-Key` başlığı koyamaz. Örnek istemci: [`web/src/lib/use-task-stream.ts`](../web/src/lib/use-task-stream.ts).

```bash
curl -N -H "X-Api-Key: $ATN_KEY" http://localhost:5130/api/tasks/stream
```

---

## Dashboard

### `GET /api/dashboard/stats?recent=100`
Yetki: `TaskRead`

```jsonc
{
  "activeCount": 2, "pendingCount": 0, "waitingCount": 1,
  "succeededCount": 84, "failedCount": 6, "cancelledCount": 1,
  "totalCount": 94, "todayCount": 12,
  "totalDurationMs": 5820000, "averageDurationMs": 64666,
  "successRate": 0.9333,
  "longestTask": { },        // en uzun süren görev
  "latestFailure": { },      // en son hata
  "recentTasks": [ ],        // son N görev
  // "recentlyFailed" ve "recentError": son 24 saatte hiçbir denemede gönderilemeyenler
  "notifications": { "pending": 0, "sent": 91, "failed": 0, "lastSentAt": "…", "lastError": null,
                     "recentlyFailed": 0, "recentError": null },
  "tokenUsage": {
    // "today" = UTC takvim günü (todayCount ile aynı pencere)
    // "lastSevenDays" = son 7 günün kayan penceresi, takvim haftası değil
    // taskCount yalnızca token bildiren görevleri sayar
    "today":         { "inputTokens": 4200, "outputTokens": 39100, "cacheCreationTokens": 165900,
                       "cacheReadTokens": 7458900, "totalTokens": 7668100, "taskCount": 12 },
    "lastSevenDays": { "inputTokens": 31000, "outputTokens": 284000, "cacheCreationTokens": 1120000,
                       "cacheReadTokens": 40300000, "totalTokens": 41735000, "taskCount": 87 }
  },
  "generatedAt": "2026-08-03T14:30:00+00:00"
}
```

### `GET /api/dashboard/analytics?days=14`
Yetki: `TaskRead` · `days` 1-90 arası; dışındaki değer kırpılır.

```jsonc
{
  "days": 14,
  "fromUtc": "2026-07-21T00:00:00+00:00",
  "totalCount": 94, "succeededCount": 84, "failedCount": 6,
  "successRate": 0.9333, "averageDurationMs": 64666,

  // Gün başına kova. Görev olmayan gün de sıfırla listede durur; eksik kovayı grafik
  // "veri yok" diye değil, önceki günle birleşmiş bir çizgi olarak çizerdi.
  "daily": [
    { "date": "2026-07-21", "totalCount": 8, "succeededCount": 7, "failedCount": 1,
      "successRate": 0.875, "averageDurationMs": 51200 }
  ],

  // Hata sınıfları, sıklığa göre. İmza ham metin değil: yol, satır ve kimlik gibi her
  // koşuda değişen parçalar düşürülür, varsa istisna tipi (ad alanı atılarak) kullanılır.
  "topErrors": [
    { "signature": "NullReferenceException", "count": 4,
      "lastSeenAt": "2026-08-03T09:12:00+00:00",
      "sampleMessage": "System.NullReferenceException: Object reference not set" }
  ],
  "generatedAt": "2026-08-03T14:30:00+00:00"
}
```

---

## Yedekler — yetki: `Admin`

Yedek dosyası veritabanının tamamıdır (denetim kaydı, parola ve anahtar özetleri dâhil);
bu yüzden `TaskRead` yetmez.

| Uç nokta | Açıklama |
|---|---|
| `POST /api/backups` | Anlık görüntü alır. Yanıt `201` + `{ "fileName", "sizeBytes", "createdAt" }` |
| `GET /api/backups` | `{ "isSupported", "directory", "items": [...] }` |
| `GET /api/backups/{fileName}` | Dosyayı `application/octet-stream` olarak indirir |

Yalnızca SQLite kurulumlarında çalışır. PostgreSQL'de `POST` `400` döner ve `isSupported`
`false` gelir — yönetilen veritabanının anlık görüntüsü sağlayıcının işidir
(bkz. [METRICS.md](METRICS.md#yedekleme)).

Dosya adı listeden doğrulanır; dizin dışına çıkan bir ad `404` alır.

---

## Metrikler

### `GET /metrics`
Yetki: `TaskRead` · Yanıt: `text/plain; version=0.0.4`

Prometheus metin biçiminde sayaçlar. Anonim değildir: kazıyıcı isteği `X-Api-Key` ile atar.
Çok kullanıcılı kurulumda değerler anahtarın sahibine aittir. Metrik listesi ve örnek
`prometheus.yml`: [METRICS.md](METRICS.md).

---

## Bildirimler

### `POST /api/notifications` — serbest bildirim
Yetki: `NotificationSend` · Yanıt: `202 Accepted`
`channel` boş bırakılırsa etkin tüm kanallara gider.

```jsonc
{
  "title": "Dikkat",
  "body": "Migration onayı bekliyor",
  "channel": "Ntfy",
  "priority": "High",
  "tags": ["warning"],
  "clickUrl": "https://github.com/…",
  "taskRunId": null
}
```

### `POST /api/notifications/test` — kanalı canlı test et
Kuyruğu atlar, sağlayıcıyı doğrudan çağırır; yapılandırma hatası anında görünür.
`{ "channel": "Ntfy", "message": "deneme" }` →
`{ "channel": "Ntfy", "isSuccess": true, "error": null, "elapsedMs": 142 }`

### `GET /api/notifications` — geçmiş
Filtreler: `channel`, `status` (`Pending|Sending|Sent|Failed|Cancelled`), `taskRunId`, `page`, `pageSize`

### `GET /api/notifications/providers`
Kayıtlı sağlayıcıların kanal listesi: `["Ntfy"]`

### Kanal yönetimi — yetki: `Admin`

| Uç nokta | İş |
|---|---|
| `GET /api/notifications/channels` | Listele (sır içeren ayarlar maskelenir) |
| `POST /api/notifications/channels` | Oluştur |
| `PUT /api/notifications/channels/{id}` | Güncelle (ayarlar birleştirilir) |
| `DELETE /api/notifications/channels/{id}` | Sil |

```jsonc
{
  "channel": "Ntfy",
  "name": "Telefon",
  "isEnabled": true,
  "settings": { "server": "https://ntfy.sh", "topic": "gizli-konum", "token": "" },
  "triggerStatuses": ["Failed", "TimedOut"],   // boş: yalnızca terminal durumlar
  "minimumPriority": "Default"
}
```

`minimumPriority` çağıranın `notify` isteğini de bağlar: eşiğin altındaki bildirim, agent
açıkça istese bile gönderilmez. Başlangıç bildirimleri (`Low`) böyle susturulur.

**Sağlayıcısı yazılmış kanallar:** `Ntfy`, `GitHub`, `GitLab`, `MobileApp`. Diğer değerler kaydedilebilir
ama bildirim üretmez.

#### GitHub / GitLab yorum kanalı

Görev sonucunu pull request / merge request'e yorum olarak yazar.

```jsonc
{
  "channel": "GitHub",
  "name": "PR yorumu",
  "settings": {
    "repository": "sahip/depo",      // GitLab: "grup/depo" ya da sayısal proje kimliği
    "token": "ghp_…",                // GitLab: glpat_… (api kapsamı)
    "apiUrl": "",                    // boş: api.github.com / gitlab.com/api/v4
    "issueNumber": "7"               // görev bir PR'a bağlı değilse buraya yazılır
  },
  "triggerStatuses": ["Succeeded", "Failed"],
  "minimumPriority": "Default"
}
```

- Hedef önce görevin `pullRequestNumber` metadata'sından, o yoksa `issueNumber` ayarından
  çözülür. İkisi de yoksa kayıt kalıcı hata sayılır ve yeniden denenmez.
- Depo adı **ayarda** durur, görevden okunmaz: aksi hâlde herhangi bir agent istediği depoya
  yorum yazdırabilirdi.
- Yorum geri çekilmez. Görev silinse bile PR'daki yorum kalır — insanların okuduğu tartışmayı
  geriye dönük değiştirmek doğru olmazdı.

### Mobil cihazlar — yetki: `TaskRead`

Her telefon `MobileApp` türünde bir kanaldır; panelde adı, öncelik eşiği ve tetikleyicileri
diğer kanallar gibi değiştirilir. Kaydı uygulama açar.

| Uç nokta | İş |
|---|---|
| `GET /api/devices/push-config` | Uygulamanın Firebase istemci ayarları. Sunucuda Firebase yoksa `{ "enabled": false }` |
| `POST /api/devices` | Telefonu kaydet: `{ "token": "<Firebase kurulum kimliği>", "name": "Pixel 7", "platform": "android" }` |
| `DELETE /api/devices/{id}` | Kaydı sil |
| `POST /api/devices/{id}/test` | Yalnızca bu telefona deneme bildirimi |

- Kayıt tekrarlanabilir: aynı telefon ikinci kez kaydolunca ad ve duraklatma korunur.
- Telefon başka bir hesapla kaydolursa önceki hesabın kaydı silinir; eski sahibin bildirimleri
  o telefona düşmez.
- Firebase hedefin artık var olmadığını söylerse kanal kendiliğinden kapatılır.

---

## API Anahtarları — yetki: `Admin`

| Uç nokta | İş |
|---|---|
| `POST /api/api-keys` | Üret. Ham anahtar **yalnızca bu yanıtta** döner. |
| `GET /api/api-keys` | Listele (maskeli) |
| `DELETE /api/api-keys/{id}` | İptal et |
| `DELETE /api/api-keys/current` | İsteği yapan anahtarı iptal eder. Yetki: `TaskRead`; mobil uygulama çıkışta çağırır. |

`{ "name": "claude-code", "scopes": "Agent", "expiresAt": null }`

Anahtar, onu üreten kullanıcıya bağlanır. Bu anahtarla açılan görevler o kullanıcının
panelinde çıkar; hesap pasife alınırsa anahtar da doğrulamayı geçemez.

---

## Kullanıcılar — yalnızca oturum + `Admin` rolü

API anahtarı bu uç noktaları **açamaz** (`401`): sızan bir anahtarla hesap açılamamalı.
Rol her istekte veritabanından okunur, çerezdeki eski talebe güvenilmez.

| Uç nokta | İş |
|---|---|
| `GET /api/users` | Listele |
| `POST /api/users` | Hesap aç |
| `PATCH /api/users/{id}` | Ad, rol veya etkinlik değiştir |
| `POST /api/users/{id}/password` | Parolayı sıfırla ve kilidi kaldır |

```jsonc
// POST /api/users
{ "email": "kisi@ornek.com", "password": "en az 12 karakter",
  "displayName": null, "role": "Member" }   // role verilmezse Member
```

```jsonc
// PATCH — verilmeyen alanlar değişmez
{ "displayName": "Yeni Ad", "role": "Admin", "isActive": false }
```

Hesap **silme yoktur**; erişim kesme yolu `isActive: false`. Yönetici kendi hesabını
pasife alamaz ve kendi rolünü kaldıramaz (`400`) — tek yöneticili kurulum kilitlenmesin.
Aynı e-posta ile ikinci hesap `400` döner (karşılaştırma harf duyarsızdır).

---

## Sağlık ve Bilgi

| Uç nokta | Açıklama |
|---|---|
| `GET /health` | Liveness — süreç ayakta mı (bağımlılık kontrolü yok) |
| `GET /health/ready` | Readiness — veritabanı erişilebilir mi. Uyanık-tutma cron'u bunu yoklar: bağlantıyı gerçekten açtığı için Supabase'in duraklatma sayacını da sıfırlar |
| `GET /api/meta` | Sürüm + geçerli tüm enum adları (istemciler sabit kodlamasın diye) |

---

## Hata Biçimi

Tüm hatalar RFC 7807 `application/problem+json` döner.

| Kod | Ne zaman |
|---|---|
| `400` | Bozuk JSON, çözülemeyen durum adı |
| `401` | Anahtar yok, geçersiz, süresi dolmuş veya iptal edilmiş |
| `403` | Anahtarın yetkisi yetersiz |
| `404` | Kayıt yok |
| `409` | Kural dışı durum geçişi |
| `422` | Doğrulama hatası (alan bazlı `errors` sözlüğü ile) |
| `429` | Hız sınırı aşıldı |
| `500` | Beklenmeyen hata (ayrıntı istemciye sızmaz) |

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Geçersiz durum geçişi",
  "status": 409,
  "detail": "'Succeeded' durumundan 'Running' durumuna geçiş yapılamaz.",
  "instance": "/api/tasks/1f7bbf58-.../status"
}
```
