# Yönetim Paneli (Sprint 3)

React 19 + TypeScript + Vite + Tailwind 4 + Radix. Dark-only, bilinçli tercih.

```bash
npm install
cp .env.example .env.local     # isteğe bağlı; backend'in ürettiği anahtarı yazın
npm run dev
```

`npm run dev` backend'i de başlatır (5130 zaten dinleniyorsa dokunmaz) ve kapanırken
başlattığı süreci kapatır. `ATN_AUTOSTART_BACKEND=0` bu davranışı kapatır.

## API anahtarı

Panel her isteğe `X-Api-Key` başlığı ekler. Anahtar `localStorage` içinde tutulur.

- Anahtar yoksa panel açılışta kapatılamaz bir kutuyla anahtarı sorar.
- `.env.local` içindeki `VITE_ATN_DEV_API_KEY` tanımlıysa geliştirmede o anahtar
  otomatik kullanılır ve kutu hiç çıkmaz.
- Bu değer **yalnızca `vite dev` derlemesine** girer. `npm run build` çıktısında
  `import.meta.env.DEV` false olduğu için dal tamamen elenir; üretim paketinde hiçbir
  anahtar gömülü değildir. Doğrulamak için:

  ```bash
  npm run build && grep -r "atn_" dist/assets/*.js   # eşleşme çıkmamalı
  ```

## Tipler backend'den üretilir

`src/lib/api-schema.ts` üretilmiş dosyadır, elle düzenlenmez. Kaynağı
`docs/openapi/swagger.json`, o da backend'in kendi sözleşmesinden çıkar.

```bash
npm run api:types            # backend'i derler, swagger.json'ı tazeler, tipleri üretir
npm run api:types:offline    # derlemeyi atlar, mevcut swagger.json'dan üretir
```

`src/lib/types.ts` yalnızca kısa takma adlar tutar (`TaskRunSummary` →
`TaskRunSummaryResponse`). Backend'de bir alan yeniden adlandırıldığında üretilen tipten
düşer ve `tsc -b` onu kullanan her satırı hata olarak gösterir — panelin sessizce boş
sütun göstermesi böyle engellenir.

Backend sözleşmesini değiştirdiyseniz `npm run api:types` çalıştırmayı unutmayın;
üretilen dosya depoya girer, CI ayrıca üretmez.

## Komutlar

| Komut | İş |
|---|---|
| `npm run dev` | Vite dev sunucusu + backend otomatik başlatma |
| `npm run build` | `tsc -b` tip denetimi + üretim derlemesi |
| `npm run preview` | Üretim çıktısını yerelde sunar (backend proxy'si yoktur) |
| `npm run lint` | oxlint |
| `npm run api:types` | Backend sözleşmesinden tip üretimi |
