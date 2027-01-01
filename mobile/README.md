# AI Task Notifier — Android uygulaması

Agent görevlerini telefondan izler, bitince ya da seni beklediğinde haber verir. Flutter ile
yazıldı; kendi sunucuna bağlanır.

## Derleme ve kurulum

Flutter 3.44 ve Android SDK 37 gerekir.

```bash
cd mobile
flutter pub get
flutter build apk --release          # build/app/outputs/flutter-apk/app-release.apk
adb install -r build/app/outputs/flutter-apk/app-release.apk
```

`android/key.properties` yoksa sürüm, hata ayıklama anahtarıyla imzalanır: kendi telefonuna
kurmaya yeter, dağıtmaya uygun değildir. Kendi anahtarın varsa dosyaya şunları yaz (dosya
depoya girmez):

```properties
storeFile=/mutlak/yol/atn.jks
storePassword=...
keyAlias=atn
keyPassword=...
```

## Sunucuya bağlanma

| Sunucu | Girilecek adres |
|---|---|
| Bulut ([DEPLOY.md](../docs/DEPLOY.md)) | `https://<ad>.onrender.com` |
| Aynı ağdaki bilgisayar | `http://192.168.x.x:5130` |
| USB ile bağlı telefon | `adb reverse tcp:5130 tcp:5130`, sonra `localhost:5130` |

Sunucu varsayılan olarak yalnızca kendi bilgisayarından erişilir. Aynı ağdan bağlanmak için
`Urls=http://0.0.0.0:5130` ile başlat; o ağdaki herkes giriş ekranına ulaşır ve trafik
şifresizdir, bu yüzden yalnızca güvendiğin ağda yap. İnternetteki bir adrese `http://` ile
bağlanmayı uygulama reddeder.

E-postayla girişte parola saklanmaz: uygulama kendine `Mobil: <telefon>` adında, yalnızca görev
okuyup yazabilen bir anahtar alır. Telefon kaybolursa panelde **API Anahtarları** ekranından o
anahtarı iptal et.

## Anlık bildirim (Firebase)

Bu adım atlanırsa uygulama çalışır ama telefona bildirim gelmez; bildirimler ntfy ile sürer.

1. [Firebase konsolunda](https://console.firebase.google.com) bir proje aç (ücretsiz plan yeter).
2. Projeye Android uygulaması ekle. Paket adı: `com.aitasknotifier.atn_mobile`.
3. İndirilen `google-services.json` uygulamaya **konmaz**; sunucuya şu değerler girilir:

   | `google-services.json` alanı | Sunucu ayarı |
   |---|---|
   | `client[0].client_info.mobilesdk_app_id` | `Notifications__Fcm__Client__AppId` |
   | `client[0].api_key[0].current_key` | `Notifications__Fcm__Client__ApiKey` |
   | `project_info.project_number` | `Notifications__Fcm__Client__SenderId` |

4. Proje ayarları > Hizmet hesapları > **Yeni özel anahtar oluştur**. İnen JSON'un içeriğini
   `Notifications__Fcm__ServiceAccountJson` olarak ver (base64 de olur) ya da dosya yolunu
   `Notifications__Fcm__ServiceAccountPath` ile göster.
5. Sunucuyu yeniden başlat, uygulamada **Ayarlar > Yeniden dene**, sonra **Deneme bildirimi
   gönder**.

> Hizmet hesabı JSON'u bir sırdır: eline geçiren herkes senin projenden bildirim gönderebilir.
> Depoya koyma. Sızarsa Google Cloud konsolunda anahtarı sil.

Telefonda Google Play Hizmetleri 26.12 ya da yenisi gerekir; eskiyse ya da hiç yoksa uygulama
"Kurulamadı" der ve bildirimsiz çalışır.

Aynı telefonda ntfy de kuruluysa her görev iki bildirim düşürür; panelde **Bildirimler**
ekranından birini durdur.

## Geliştirme

```bash
flutter analyze
flutter test
```

```
lib/core/    tema, biçimler, sunucu adresi kuralları
lib/data/    HTTP istemcisi, modeller, oturum ve önbellek
lib/state/   Riverpod denetleyicileri: oturum, canlı akış, listeler
lib/push/    Firebase ve cihaz kaydı (testlerde sahtesi kullanılır)
lib/ui/      ekranlar ve ortak parçalar
```

Renkler web paneliyle aynıdır. Durum renkleri yalnızca durumu anlatır ve yanında hep simge ya da
yazı bulunur. Uygulama yalnızca koyu temalıdır.

iOS klasörü yok: denenmedi. Eklemek için `flutter create --platforms ios .` çalıştırılır;
bildirim için ayrıca APNs anahtarı ve iOS uygulama kimliği gerekir.
