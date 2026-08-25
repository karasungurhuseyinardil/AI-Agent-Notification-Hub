# AI Task Notifier — VS Code eklentisi

Agent görevlerinin durumunu VS Code'un durum çubuğunda gösterir. Değişiklikler backend'in
canlı akışından (`GET /api/tasks/stream`) gelir; akış kurulamazsa seyrek yoklamaya düşer.

```
$(sync~spin) ATN: 2 aktif · 1 bekliyor
```

Bekleyen görev en acil bilgidir: agent izin istiyor ve iş orada duruyor. Durum çubuğuna
tıklamak paneli tarayıcıda açar.

**Eklenti görev açmaz.** Görevleri agent'lar açar (hook'lar, `atn` CLI'ı, ham API); buradaki
iş yalnızca bakmaktır. İkinci bir yazma yolu, aynı işin iki yerden farklı raporlanması
demek olurdu.

## Kurulum (geliştirme)

```bash
cd editor/vscode
npm install
npm run compile
```

Sonra VS Code'da bu klasörü açıp **F5** ile "Extension Development Host" başlatın.

> **Komut satırından açarken yola dikkat.** `code --extensionDevelopmentPath=<yol>` verilen
> yol boşluk içeriyorsa (`.../AI Agent Notification Hub/editor/vscode`) `code.cmd` argümanı
> parçalıyor: pencere "[Extension Development Host]" başlığıyla açılır, ama eklenti hiç
> yüklenmez ve hata da vermez. Yolu tırnak içine alın ya da boşluksuz bir kopyadan açın.
> Yüklendiğini doğrulamak için **Help → Toggle Developer Tools** yerine günlüğe bakmak daha
> hızlı: `<user-data-dir>/logs/*/window1/exthost/exthost.log` içinde
> `_doActivateExtension atn.ai-task-notifier` satırı görünmeli.

Paketlemek için (`@vscode/vsce` global kuruluysa):

```bash
npm run package     # ai-task-notifier-0.1.0.vsix üretir
code --install-extension ai-task-notifier-0.1.0.vsix
```

## Ayarlar

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `atn.url` | `http://localhost:5130` | Backend adresi |
| `atn.refreshSeconds` | `60` | Canlı akış kapalıyken yoklama aralığı (en az 10) |
| `atn.apiKey` | *(boş)* | Geriye dönük uyumluluk; **kullanmayın** |

**Anahtarı ayar dosyasına yazmayın.** `AI Task Notifier: API anahtarını gir` komutu anahtarı
VS Code'un gizli deposunda (`SecretStorage`) tutar. Ayar dosyaları depoya işlenir ve
paylaşılan makinelerde okunur; gizli depo işletim sisteminin anahtarlığını kullanır.

## Komutlar

| Komut | İş |
|---|---|
| `AI Task Notifier: Paneli aç` | Paneli tarayıcıda açar |
| `AI Task Notifier: Durumu yenile` | Sayaçları hemen tazeler |
| `AI Task Notifier: API anahtarını gir` | Anahtarı gizli depoya yazar |

Yetki olarak `TaskRead` yeten bir anahtar yeterlidir; eklenti yazma uç noktalarına hiç
dokunmaz.

## Durum çubuğu ne gösterir

| Görüntü | Anlamı |
|---|---|
| `$(check) ATN: 0 aktif` | Çalışan iş yok |
| `$(sync~spin) ATN: 2 aktif` | İki görev sürüyor |
| `$(question) ATN: 1 aktif · 1 bekliyor` | Bir agent izin bekliyor — en acil hâl |
| `$(warning) ATN: bağlantı yok` | Backend'e ulaşılamadı; ipucunda gerekçe var |
| `$(key) ATN: anahtar yok` | Tıklayın, anahtar sorulur |

Değişiklikler canlı akıştan gelir; akış koparsa `atn.refreshSeconds` aralığıyla yoklamaya
düşer ve üstel geri çekilmeyle yeniden bağlanmayı dener.
