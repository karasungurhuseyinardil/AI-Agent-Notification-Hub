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
