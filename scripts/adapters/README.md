# Agent adaptörleri

Claude Code'un hook köprüsü [`scripts/claude/`](../claude/) altında. Burada duran üç şey,
hook API'si olmayan araçlar için:

| Dosya | Kimin için |
|---|---|
| [`atn.py`](atn.py) | OpenAI Agents SDK, Gemini SDK, LangChain, kendi Python döngünüz |
| [`atn-wrap.sh`](atn-wrap.sh) | Cursor, Windsurf, CI adımları — terminalden komut çalıştıran her araç |
| Aşağıdaki kurallar | Cursor / Windsurf yapılandırması |

Hepsi aynı üç API çağrısını yapar (`POST /api/tasks`, `/status`, `/complete`); ATN
kapalıyken hiçbiri asıl işi durdurmaz, yalnızca bildirim düşmez.

---

## Python: OpenAI / Gemini / kendi döngünüz

`atn.py` bağımlılıksızdır (yalnızca standart kütüphane). Kopyalayın ve içe aktarın:

```python
from atn import task

with task("Haftalık rapor üret", project="analytics", kind="Analysis") as run:
    response = client.responses.create(model="gpt-5", input=prompt)
    run.tokens_from_openai(response)          # token ve model bilgisi göreve yazılır
    run.log("Rapor üretildi, PDF'e dönüştürülüyor")
```

Blok bittiğinde görev başarıyla kapanır ve telefona bildirim düşer. İstisna fırlarsa görev
`Failed` olur, hata mesajı bildirimde görünür ve istisna yeniden fırlatılır — `try/except`
yazmanız gerekmez.

**Gemini:**

```python
with task("Görsel açıklamaları üret") as run:
    response = model.generate_content(prompt)
    run.tokens_from_gemini(response)
```

**Uzun süren adımlar** için ara durum bildirin; panelde nerede olduğunuz görünür:

```python
run.status("TestsRunning", "38 test çalışıyor")
run.status("Waiting", "Onay bekleniyor", notify=True)   # telefonu titretir
```

Yapılandırma ortam değişkenlerinden okunur: `ATN_URL` (varsayılan
`http://localhost:5130`) ve `ATN_KEY`. Anahtar yoksa modül sessizce devre dışı kalır.

Token kalemleri neden ayrı ayrı okunuyor: önbellekten okunan token, girdi token'ından çok
daha ucuz. `cached_tokens` düşülmezse maliyet raporu olduğundan yüksek çıkar.

---

## Cursor ve Windsurf

İkisinin de Claude Code'daki gibi bir olay hook'u yok; ikisi de komut çalıştırıyor. Uzun
süren komutu sarmalayın:

```bash
scripts/adapters/atn-wrap.sh "Test paketi" -- npm test
```

Komut ekrana normal çalışıyormuş gibi yazar; sarmalayıcı yalnızca görev açar, çıkış kodunu
okur ve kapatır. Hata durumunda çıktının son satırları bildirime gider.

Kalıcı hâle getirmek için agent'a kural verin.

**Cursor** — `.cursor/rules/atn.md`:

```markdown
Uzun süren komutları (test, build, migration, deploy) doğrudan çalıştırma.
Şu sarmalayıcıyla çalıştır:

  scripts/adapters/atn-wrap.sh "<kısa başlık>" -- <komut>

Saniyeler süren komutlarda (ls, cat, git status) sarmalayıcıyı kullanma.
```

**Windsurf** — `.windsurfrules` dosyasına aynı metin.

`ATN_KEY` ve `ATN_URL` değerlerini kabuk profilinize koyun; sarmalayıcı oradan okur.
Windows'ta Git Bash ile çalışır.

---

## Ham API

Adaptör yazmadan da bağlanabilirsiniz: üç istek yeter, tamamı
[`docs/API.md`](../../docs/API.md) içinde. `externalId` verirseniz çağrı idempotenttir —
aynı değerle ikinci istek yeni görev açmaz, mevcut olanı döner. Yeniden denenen bir
adımın panelde ikinci kez belirmesi böyle engellenir.
