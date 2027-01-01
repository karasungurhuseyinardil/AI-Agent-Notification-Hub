# Metrikler, Analitik ve Yedekleme

Üç ayrı iş, tek belge: sayaçları dışarı vermek (Prometheus), panelde trend okumak
(analitik uç noktası) ve veriyi kaybetmemek (yedekleme).

---

## Prometheus

Uygulama `/metrics` adresinde Prometheus metin biçiminde yayın yapar. Sayaçlar panelin
okuduğu istatistiklerin aynısıdır — ikinci bir hesap yolu yok, grafik ile panel birbirini
yalanlamaz.

**Uç nokta kimlik doğrulaması ister.** Sayılar kimin ne kadar iş yaptığını gösteriyor;
anonim bırakmak kurulumun iş hacmini herkese açardı. `TaskRead` yetkisi olan bir anahtar
yeter. Çok kullanıcılı kurulumda dönen değerler anahtarın sahibine aittir; kayıt yalıtımı
burada da geçerlidir.

`prometheus.yml`:

```yaml
scrape_configs:
  - job_name: ai-task-notifier
    scrape_interval: 30s
    metrics_path: /metrics
    static_configs:
      - targets: ["localhost:5130"]
    http_headers:
      X-Api-Key:
        # Dosyadan da okunabilir (`values` yerine `files`); buraya düz yazılan anahtar
        # yapılandırma dosyasını paroladan sayılır kılar.
        values: ["atn_..."]
```

> `http_headers` Prometheus 2.53+ ile geldi. Daha eski sürümde araya bir ters vekil koyup
> başlığı orada eklemek gerekir. Bu yapılandırma Prometheus 3.x ile denendi: hedef `up`
> durumuna geçiyor ve kimlik doğrulamalı uç nokta sorunsuz kazınıyor.

### Yayınlanan sayaçlar

| Metrik | Tür | Anlamı |
|---|---|---|
| `atn_build_info{version}` | gauge | Sürüm; değer hep 1, bilgi etikettedir |
| `atn_tasks_total{status}` | gauge | Duruma göre görev sayısı (`active`, `pending`, `waiting`, `succeeded`, `failed`, `cancelled`) |
| `atn_tasks_recorded_total` | gauge | Kayıtlı toplam görev |
| `atn_tasks_today` | gauge | Bugün başlayan görev |
| `atn_task_success_rate` | gauge | Biten görevlerde başarı oranı (0-1) |
| `atn_task_duration_seconds_total` | counter | Görevlerin toplam çalışma süresi |
| `atn_task_duration_seconds_avg` | gauge | Ortalama görev süresi |
| `atn_notifications{state}` | gauge | Kuyruk durumu (`pending`, `sent`, `failed`) |
| `atn_tokens{window}` | gauge | Token tüketimi (`today`, `7d`) |
| `atn_token_cost_usd{window}` | gauge | USD maliyet; fiyatı bilinmeyen model dışarıdadır |

### Grafana

[`docs/grafana/atn-dashboard.json`](grafana/atn-dashboard.json) hazır panoyu taşır:
**Dashboards → New → Import → Upload JSON file**, ardından Prometheus veri kaynağını seçin.

Pano Grafana 13.x'e içe aktarılıp doğrulandı: dokuz panelin tüm sorguları veri kaynağı
üzerinden seri döndürüyor. Veri kaynağı `${datasource}` değişkeninden seçilir; içe
aktarırken sorulan tek şey budur.

İzlenmeye değer iki alarm:

```promql
# Bildirim kuyruğu birikiyor: dağıtıcı ya da sağlayıcı sorunlu.
atn_notifications{state="pending"} > 25

# Başarı oranı düştü (en az bir iş bitmişken).
atn_task_success_rate < 0.7 and atn_tasks_recorded_total > 10
```

---

## Analitik uç noktası

```
GET /api/dashboard/analytics?days=14
```

Pencere 1-90 gün arasıdır, dışındaki değer kırpılır. Yanıt üç şey taşır:

- **`daily`** — gün gün kova. Görev olmayan gün de sıfırla listede durur; eksik kovayı
  grafik "veri yok" diye değil, önceki günle birleşmiş bir çizgi olarak çizerdi.
- **`averageDurationMs`, `successRate`** — pencerenin toplamı.
- **`topErrors`** — hata sınıfları, sıklığa göre.

Kovalar UTC gün başına hizalanır: "son 14 gün" 14 takvim kovasıdır, 336 saat değil.

### Hata sınıflandırması

Ham hata metniyle gruplamak işe yaramıyor — aynı hata her koşuda farklı yol, satır ve
kimlik taşıdığı için her kayıt kendi grubunu açar ve "en sık hata" listesi bir kez görülmüş
yüz satıra dönerdi. İmza şöyle üretiliyor (`ErrorClassifier`):

1. Yalnızca ilk satır okunur — yığın izi hatayı değil çağrı zincirini anlatır.
2. Metinde bir istisna tipi varsa (`...Exception` / `...Error`) imza odur; ad alanı düşer,
   yani `System.IO.IOException` ile `IOException` aynı gruptur.
3. Tip yoksa yollar, kimlikler ve sayılar yer tutucuyla değiştirilip metin kısaltılır.
4. Mesaj yoksa imza `Bilinmeyen hata` olur.

Panelde bu tablo Kontrol Paneli'ndeki **Trend ve Hata Analizi** kutusunda görünür.

---

## Yedekleme

Yedek, SQLite kurulumlarında uygulamanın kendisi tarafından alınır:

```
POST /api/backups          yeni yedek alır (Admin yetkisi)
GET  /api/backups          yedekleri listeler
GET  /api/backups/{ad}     yedek dosyasını indirir
```

Kopyalama `VACUUM INTO` ile yapılır: motor kaynağı okurken kilidi kendi yönetir, uygulama
çalışırken alınan yedek yarım işlem içermez. Dosyayı düz kopyalamak bunu vermez — WAL
dosyasındaki henüz birleşmemiş sayfalar kopyanın dışında kalır ve yedek bozuk açılır.

Yedek dosyası veritabanının tamamıdır: görevler, denetim kaydı, parola özetleri ve API
anahtarı özetleri dâhil. Bu yüzden uç noktalar `Admin` yetkisi ister; görev okuma yetkisi
olan bir anahtar buradan veri çekemez.

`appsettings.json`:

```json
"Backup": {
  "Enabled": true,
  "Directory": "backups",
  "IntervalHours": 24,
  "RetainCount": 7,
  "RunOnStartup": false
}
```

- **`Directory`** göreli yol çalışma dizinine göre çözülür; taşınabilir dağıtımda bu exe'nin
  klasörüdür, yani yedekler de flash bellekte kalır.
- **`IntervalHours`** son yedekten sayılır, uygulamanın açılışından değil. Her gün kapanan
  bilgisayarda süresi geçmiş yedek, açılıştan yaklaşık bir dakika sonra alınır.
- **`RetainCount`** tavanını aşan en eski dosyalar her yedekten sonra silinir. `0` temizliği
  kapatır — o zaman diski kendiniz izleyin.
- **`RunOnStartup`** varsayılan kapalı: sık yeniden başlayan bir kurulumda her açılış bir
  yedek üretir ve saklama tavanı asıl günlük yedekleri birkaç dakikada silerdi.

### PostgreSQL

Uygulama içinden yedek alınmaz; `POST /api/backups` 400 döner ve arka plan turu hiç
çalışmaz.

- **Supabase:** günlük yedek ücretli planlardadır (Pro'da son 7 gün). **Ücretsiz planda yedek
  yoktur**, aşağıdaki komutu kendiniz çalıştırın.
- **Windows bilgisayarınıza günlük yedek:** sunucuya verdiğiniz bağlantı dizesini
  `~/.atn/secrets/postgres.txt` dosyasına yazın, sonra:

  ```powershell
  .\scripts\service\backup-postgres.ps1            # şimdi bir yedek alır
  .\scripts\service\backup-postgres.ps1 -Install   # her gün 13:00'te, bilgisayar kapalıysa açılınca
  ```

  Son 14 yedek `~/.atn/backups/postgres` altında durur; alınamazsa telefona bildirim gider.
  PostgreSQL istemci araçları (`pg_dump`) kurulu olmalıdır.
- **Diğer sistemler:** `pg_dump` — örneğin günde bir kez cron ile:

  ```bash
  pg_dump "$ATN_CONNECTION_STRING" --format=custom --file="atn-$(date +%F).dump"
  ```

Yedeğin var olduğunu sanmakla var olması arasındaki farkı kapatan tek şey geri yükleme
denemesidir; yılda bir kez boş bir veritabanına geri yükleyip panelin açıldığını görün.
