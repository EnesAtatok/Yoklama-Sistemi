# Yoklama API sözleşmesi

Sunucu: `Yoklama.Api` (K2). İstemciler: kamera uygulaması (K1, K4) ve öğretmen paneli (K3, K4).
Makinenin okuyacağı şema: [`docs/openapi.json`](openapi.json) (`./Yoklama.Api/openapi-uret.sh` ile üretilir).
Bu belgedeki bütün örnekler, geliştirme sunucusunun örnek veriyle verdiği gerçek yanıtlardır (token'lar kısaltıldı).
Örnekler **temiz veritabanında** şu sırayla alındı: giriş → BLM301'de oturum 13 açılır → öğrenci 1231600001 kamerayla
gelir → öğretmen onu "gelmedi" olarak düzeltir → rapor → oturum 13 bitirilir → oturum listesi → yeni öğrenci kaydı.
Aynı sırayla denendiğinde id'ler, sayılar, kodlar ve mesajlar aynı çıkar; zamanlar ve `traceId` her çalıştırmada farklıdır.

İçindekiler: [Hızlı başlangıç](#hızlı-başlangıç) · [Genel kurallar](#genel-kurallar) · [Hata kodları](#hata-kodları) ·
[Kimlik](#kimlik) · [Dersler](#dersler) · [Oturumlar](#oturumlar) · [Yoklama (kamera)](#yoklama-kamera) ·
[Elle düzeltme](#elle-düzeltme) · [Öğrenciler (kamera)](#öğrenciler-kamera) · [Raporlar](#raporlar) ·
[SignalR](#signalr) · [Veri modeli](#veri-modeli) · [Varsayımlar](#varsayımlar) ·
[Bilinen sınırlamalar](#bilinen-sınırlamalar) · [Değişiklikler](#değişiklikler)

---

## Hızlı başlangıç

Sunucuyu örnek veriyle çalıştır (ilk çalıştırmada veritabanı oluşur ve `docs/test-verisi/ornek-veri.json` yüklenir):

```sh
cd Yoklama.Api
dotnet run            # http://localhost:5000  (macOS'ta 5000 doluysa: dotnet run -- --urls http://localhost:5080)
```

**1. Giriş yap, token al** (geliştirme şifresi `Yoklama2026!`):

```sh
TOKEN=$(curl -s -X POST http://localhost:5000/api/auth/giris \
  -H 'Content-Type: application/json' \
  -d '{"eposta":"selin.karaca@ornek.edu.tr","sifre":"Yoklama2026!"}' \
  | sed -E 's/.*"token":"([^"]+)".*/\1/')
```

**2. Oturum başlat** (BLM301, ders 1). Yanıttaki `id` oturum numarasıdır; temiz veritabanında `13`:

```sh
curl -s -X POST http://localhost:5000/api/oturumlar \
  -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"dersId":1}'
```

**3. Kamera olarak yoklama gönder** (geliştirme cihaz anahtarı `gelistirme-cihaz-anahtari`):

```sh
curl -s -X POST http://localhost:5000/api/yoklama \
  -H 'X-Cihaz-Anahtari: gelistirme-cihaz-anahtari' -H 'Content-Type: application/json' \
  -d '{"oturumId":13,"ogrenciNo":"1231600001","mesafe":48.7}'
```

Swagger arayüzü: <http://localhost:5000/swagger>. "Authorize" ile token ya da cihaz anahtarı girilip uçlar denenebilir.
Swagger yalnızca Development'ta varsayılan olarak açıktır; yayında `Swagger__Acik=true` ile açılır.
Şema dosyası için sunucu gerekmez: `./Yoklama.Api/openapi-uret.sh`.

---

## Genel kurallar

| Konu | Kural |
|---|---|
| Kök adres | Geliştirme `http://localhost:5000`. Yayında panel ile aynı adres (panel `wwwroot`'tan sunulur). |
| Panel kimliği | `Authorization: Bearer <token>` (JWT, `POST /api/auth/giris`). Varsayılan geçerlilik 8 saat. |
| Kamera kimliği | `X-Cihaz-Anahtari: <anahtar>`. Anahtarlar sunucu ayarındadır (`Cihaz:Anahtarlar`). |
| Hub kimliği | JWT, `access_token` sorgu parametresiyle (`@microsoft/signalr` bunu `accessTokenFactory` ile kendisi yapar). |
| JSON | Alan adları camelCase. Enumlar küçük harfli metin: `durum: "acik" \| "kapali"`, `kaynak: "kamera" \| "elle"`. Değeri olmayan alanlar atlanmaz, `null` yazılır. |
| Zaman | Saklama ve yanıtlar **UTC, ISO 8601** (`2026-11-02T06:00:00Z`). İstekte ofsetli zaman kabul edilir (`2026-11-02T09:00:00+03:00`). Yalnızca Excel Türkiye saatiyle yazılır. |
| Öğrenci no | Tam **10 hane**, yalnızca rakam. Kural tek yerde: `Yoklama.Ortak.OgrenciNoKurali.Uzunluk`. |
| Sahiplik | Öğretmen yalnızca kendi derslerini, oturumlarını ve raporlarını görür. Başkasının kaynağı **404** döner (var olduğu belli olmaz). Kamera bütün dersleri görür. |
| Tekrar gönderim | `POST /api/yoklama`, `POST /api/ogrenciler`, `POST /api/dersler/{id}/ogrenciler`: ilk kayıtta **201**, aynısı tekrar gelirse **200** ve mevcut kayıt. Eşzamanlı çift istekte de sonuç aynıdır (tekil indeks korur, 500 dönmez). |
| Ortak tipler | Kamera, `Yoklama.Ortak` projesindeki DTO'ları ve `OrtakJson.Secenekler` JSON ayarlarını kullanmalı. |

### Hata biçimi

Bütün hatalar `application/problem+json` (RFC 9457 ProblemDetails) ve üç ek alan içerir:

```json
{
  "type": "https://tools.ietf.org/html/rfc4918#section-11.2",
  "title": "İşlem kurallara aykırı",
  "status": 422,
  "detail": "1231600007 numaralı öğrencinin açık rızası yok; kamerayla yoklama alınamaz. Öğretmen elle işaretleyebilir.",
  "kod": "RIZA_YOK",
  "mesaj": "1231600007 numaralı öğrencinin açık rızası yok; kamerayla yoklama alınamaz. Öğretmen elle işaretleyebilir.",
  "traceId": "0HNQFK1IKQNGI:00000001"
}
```

- `mesaj`: kullanıcıya gösterilecek Türkçe metin (panel önce bunu okur).
- `kod`: makinenin karar vereceği sabit kod (aşağıdaki tablo).
- `traceId`: sunucu logunda aramak için.
- 400 doğrulama hatalarında ayrıca `errors` alanı vardır: `{ "eposta": ["E-posta boş olamaz."] }`.

### Kameranın çevrimdışı kuyruğu için kural

| Yanıt | Anlamı | Kamera ne yapmalı |
|---|---|---|
| 201 / 200 | Kaydedildi / zaten vardı | Kuyruktan sil |
| 401 | Cihaz anahtarı yanlış ya da yok | Kuyrukta tut, yöneticiyi uyar (kayıt geçersiz değil, ayar yanlış) |
| 401 dışındaki 4xx (400, 404, 409, 422) | Kalıcı ret | Kuyruktan sil, `kod` ve `mesaj`ı logla. Öğrenci kaydı `OGRENCI_NO_KULLANIMDA` aldıysa o numaranın yoklama ve ders kayıtlarını gönderme (numara başkasının) |
| 5xx, zaman aşımı, ağ hatası | Geçici | Kuyrukta tut, sonra tekrar dene |

---

## Hata kodları

| HTTP | `kod` | Ne zaman |
|---|---|---|
| 400 | `GECERSIZ_ISTEK` | Bozuk JSON, eksik zorunlu alan, geçersiz öğrenci no, boş ad, rıza verildi ama sürüm yok |
| 401 | `KIMLIK_DOGRULAMA_GEREKLI` | Token/anahtar yok, geçersiz ya da süresi dolmuş; panel ucuna cihaz anahtarıyla gelmek (ve tersi) |
| 401 | `GIRIS_HATALI` | E-posta ya da şifre yanlış (ikisi ayırt edilmez) |
| 404 | `BULUNAMADI` | Bilinmeyen adres |
| 404 | `DERS_BULUNAMADI` | Ders yok ya da öğretmenin değil |
| 404 | `OTURUM_BULUNAMADI` | Oturum yok ya da öğretmenin dersine ait değil |
| 404 | `OGRENCI_BULUNAMADI` | Bu numara/kimlikle öğrenci yok |
| 409 | `ACIK_OTURUM_VAR` | Derste zaten açık oturum var |
| 409 | `OGRENCI_NO_KULLANIMDA` | Numara başka bir ad soyadla kayıtlı |
| 409 | `CAKISMA` | Beklenmeyen eşzamanlı değişiklik (tekrar deneyin) |
| 429 | `COK_FAZLA_DENEME` | Aynı IP'den çok fazla giriş denemesi (`POST /api/auth/giris`); `Retry-After` başlığı kaç saniye bekleneceğini söyler |
| 422 | `OTURUM_KAPALI` | Oturum kapalı ve yoklama zamanı oturum aralığının dışında |
| 422 | `DERSE_KAYITLI_DEGIL` | Öğrenci bu derse kayıtlı değil |
| 422 | `RIZA_YOK` | Öğrencinin açık rızası yok (kamera kaydı) |
| 422 | `ZAMAN_GECERSIZ` | Zaman ileri tarihte ya da oturum başlangıcından önce (2 dk tolerans) |
| 500 | `SUNUCU_HATASI` | Beklenmeyen hata (`traceId` ile log'a bakın) |

---

## Kimlik

### `POST /api/auth/giris`
**Kim:** panel · **Yetki:** yok

İstek:
```json
{ "eposta": "selin.karaca@ornek.edu.tr", "sifre": "Yoklama2026!" }
```
Yanıt `200`:
```json
{
  "token": "eyJhbGciOiJIUzI1NiIs...",
  "sonGecerlilik": "2026-12-01T19:44:02.495472Z",
  "ogretmen": { "id": 1, "adSoyad": "Selin Karaca", "eposta": "selin.karaca@ornek.edu.tr" }
}
```
E-posta büyük/küçük harf duyarsızdır. Hatalar: `400 GECERSIZ_ISTEK`, `401 GIRIS_HATALI`, `429 COK_FAZLA_DENEME`.

**Hız sınırı:** IP başına pencere içinde sınırlı deneme (varsayılan dakikada 10; başarılı girişler de sayılır).
Aşılınca pencere bitene kadar bütün denemeler, doğru şifreyle olsa da, reddedilir:
```
HTTP/1.1 429 Too Many Requests
Retry-After: 60
```
```json
{ "type": "https://tools.ietf.org/html/rfc6585#section-4", "title": "Çok fazla istek", "status": 429,
  "detail": "Çok fazla giriş denemesi. 60 saniye sonra tekrar deneyin.", "kod": "COK_FAZLA_DENEME",
  "mesaj": "Çok fazla giriş denemesi. 60 saniye sonra tekrar deneyin.", "traceId": "0HNQFNK69HQ1R:00000001" }
```
Sınır yalnızca bu uçtadır; giriş yapılmış isteklere uygulanmaz. Ayar: `HizSiniri:Giris:IzinSayisi`, `HizSiniri:Giris:PencereSaniye`.

---

## Dersler

### `GET /api/dersler`
**Kim:** panel, kamera · **Yetki:** JWT (yalnızca giriş yapan öğretmenin dersleri) ya da cihaz anahtarı (bütün dersler;
kayıt ekranında öğrencinin derslerini seçmek için). Koda göre sıralı.

```json
[
  { "id": 1, "kod": "BLM301", "ad": "Veritabanı Yönetim Sistemleri", "ogretmenId": 1 },
  { "id": 2, "kod": "BLM305", "ad": "Yazılım Mühendisliği", "ogretmenId": 1 }
]
```

### `GET /api/dersler/{id}/ogrenciler`
**Kim:** panel, kamera · **Yetki:** JWT (kendi dersi) ya da cihaz anahtarı (her ders). Öğrenci numarasına göre sıralı.

```json
[
  { "id": 6, "ogrenciNo": "1231600006", "adSoyad": "Emine Yıldız", "rizaTarihi": "2026-10-05T12:30:00Z", "rizaSurumu": null },
  { "id": 7, "ogrenciNo": "1231600007", "adSoyad": "Ali Yıldırım", "rizaTarihi": null, "rizaSurumu": null }
]
```
`rizaTarihi: null` → açık rıza yok; kamerayla yoklama alınamaz. Hatalar: `404 DERS_BULUNAMADI`.

### `POST /api/dersler/{id}/ogrenciler`
**Kim:** panel, kamera · **Yetki:** JWT (kendi dersi) ya da cihaz anahtarı (her ders). Kamerada kaydedilmiş öğrenciyi
derse ekler. Kamera bunu kayıt ekranında seçilen dersler için, öğrenci kaydından sonra çağırır.
Dersten çıkarma (`DELETE`) yalnızca öğretmendedir.

İstek: `{ "ogrenciNo": "1231600031" }` · Yanıt: `201` (eklendi) ya da `200` (zaten kayıtlı), gövde `OgrenciDto`.
Açık oturum varsa gruba `OturumListesiDegisti` (`derse_eklendi`) gider.
Hatalar: `400 GECERSIZ_ISTEK`, `404 DERS_BULUNAMADI`, `404 OGRENCI_BULUNAMADI`.

### `DELETE /api/dersler/{id}/ogrenciler/{ogrenciId}`
**Kim:** panel · **Yetki:** JWT (kendi dersi). Yanıt `204` (öğrenci derste değilse de `204`).
Eski yoklama kayıtları **silinmez** (bkz. [Varsayımlar](#varsayımlar)). Açık oturum varsa `OturumListesiDegisti` (`dersten_cikarildi`).
Hatalar: `404 DERS_BULUNAMADI`.

---

## Oturumlar

### `POST /api/oturumlar`
**Kim:** panel · **Yetki:** JWT (kendi dersi). Bir derste aynı anda **tek** açık oturum olur.

İstek: `{ "dersId": 1 }` · Yanıt `201`, `Location: /api/oturumlar/13/yoklama`:
```json
{ "id": 13, "dersId": 1, "baslangic": "2026-12-01T11:44:02.621399Z", "bitis": null, "durum": "acik" }
```
Hatalar: `404 DERS_BULUNAMADI`, `409 ACIK_OTURUM_VAR` (mesajda açık oturumun numarası yazar).

### `POST /api/oturumlar/{id}/bitir`
**Kim:** panel · **Yetki:** JWT. Yanıt `200` `OturumDto` (`durum: "kapali"`, `bitis` dolu). Zaten kapalıysa olduğu gibi döner.
Oturumu gerçekten kapatan istek gruba `OturumBitti` gönderir; zaten kapalı oturum için (ya da eşzamanlı ikinci istekte) gönderilmez.
Hatalar: `404 OTURUM_BULUNAMADI`.

### `GET /api/oturumlar?dersId={dersId}`
**Kim:** panel (geçmiş oturumlar) · **Yetki:** JWT. En yeni başta.
`dersId` yoksa öğretmenin bütün derslerinin oturumları; varsa yalnızca o ders.

```json
[
  { "id": 13, "dersId": 1, "baslangic": "2026-12-01T11:44:02.621399Z", "bitis": "2026-12-01T11:44:02.769572Z", "durum": "kapali" },
  { "id": 4, "dersId": 1, "baslangic": "2026-11-23T06:00:00Z", "bitis": "2026-11-23T07:50:00Z", "durum": "kapali" }
]
```
Hatalar: `404 DERS_BULUNAMADI` (başkasının ya da olmayan ders).

### `GET /api/oturumlar/aktif`
**Kim:** kamera · **Yetki:** cihaz anahtarı. Açık oturumlar (birden fazla ders aynı anda açık olabilir).

```json
[ { "id": 13, "dersId": 1, "dersKod": "BLM301", "dersAd": "Veritabanı Yönetim Sistemleri", "baslangic": "2026-12-01T11:44:02.621399Z" } ]
```

### `GET /api/oturumlar/{id}/gelenler`
**Kim:** kamera (sayaç ve "son gelenler", birkaç saniyede bir) · **Yetki:** cihaz anahtarı.
Oturumda şu an `geldi: true` olan öğrenciler (en son gelen başta) ve dersin öğrenci sayısı. Öğretmenin panelden
"gelmedi" yaptığı öğrenci listede **yer almaz**; kamera bunu görünce o öğrenciyi yeniden tanırsa tekrar gönderir.

```json
{ "oturumId": 13, "durum": "acik", "toplam": 21,
  "gelenler": [ { "ogrenciNo": "1231602044", "adSoyad": "Emir Öztürk", "zaman": "2026-12-05T09:36:21Z", "kaynak": "kamera" } ] }
```
Hatalar: `404 OTURUM_BULUNAMADI`.

### `GET /api/oturumlar/{id}/yoklama`
**Kim:** panel (canlı oturum, oturum detayı, geçmiş oturum) · **Yetki:** JWT.
Dersin şu an kayıtlı **bütün** öğrencileri (numaraya göre sıralı) ve özet sayılar.

```json
{
  "oturum": { "id": 13, "dersId": 1, "baslangic": "2026-12-01T11:44:02.621399Z", "bitis": null, "durum": "acik" },
  "ders": { "id": 1, "kod": "BLM301", "ad": "Veritabanı Yönetim Sistemleri", "ogretmenId": 1 },
  "ogrenciler": [
    { "ogrenciId": 1, "ogrenciNo": "1231600001", "adSoyad": "Ahmet Yılmaz", "rizaTarihi": "2026-09-24T12:20:00Z",
      "geldi": false, "zaman": "2026-12-01T11:44:02.685Z", "kaynak": "elle", "mesafe": 48.7,
      "duzeltenOgretmenId": 1, "duzeltmeZamani": "2026-12-01T11:44:02.725977Z" },
    { "ogrenciId": 2, "ogrenciNo": "1231600002", "adSoyad": "Ayşe Kaya", "rizaTarihi": "2026-09-25T10:39:00Z",
      "geldi": false, "zaman": null, "kaynak": null, "mesafe": null,
      "duzeltenOgretmenId": null, "duzeltmeZamani": null }
  ],
  "toplamOgrenci": 18, "gelenSayisi": 0, "elleSayisi": 0, "kameraSayisi": 0, "katilimYuzdesi": 0
}
```
- `geldi: false` iki anlama gelir: kayıt yok (`kaynak: null`) ya da öğretmen "gelmedi" diye düzeltti (`kaynak: "elle"`, `duzeltenOgretmenId` dolu).
- `elleSayisi` / `kameraSayisi` yalnızca `geldi: true` satırları sayar. `katilimYuzdesi` 0-100, bir ondalık.

Hatalar: `404 OTURUM_BULUNAMADI`.

---

## Yoklama (kamera)

### `POST /api/yoklama`
**Kim:** kamera · **Yetki:** cihaz anahtarı.

İstek (`Yoklama.Ortak.YoklamaGonderIstegi`):
```json
{ "oturumId": 13, "ogrenciNo": "1231600001", "zaman": "2026-12-01T14:44:02+03:00", "mesafe": 48.7 }
```
| Alan | Zorunlu | Açıklama |
|---|---|---|
| `oturumId` | evet | `GET /api/oturumlar/aktif`'ten. Çevrimdışı kuyrukta kaydın alındığı oturum saklanmalı. |
| `ogrenciNo` | evet | 10 hane |
| `zaman` | hayır | Tanıma anı. Boşsa sunucu saati. Kuyruktan gönderilirken gerçek tanıma anı yazılmalı. |
| `mesafe` | hayır | LBPH uzaklığı (küçük = daha emin), ≥ 0 |

Yanıt `201` (yeni) ya da `200` (bu oturumda bu öğrenci için kayıt zaten var; **mevcut kayıt olduğu gibi** döner):
```json
{ "id": 166, "oturumId": 13, "ogrenciId": 1, "ogrenciNo": "1231600001", "adSoyad": "Ahmet Yılmaz",
  "zaman": "2026-12-01T11:44:02.685Z", "kaynak": "kamera", "mesafe": 48.7, "geldi": true,
  "duzeltenOgretmenId": null, "duzeltmeZamani": null }
```

Kontrol sırası:
1. Biçim (`400`) → oturum var mı (`404 OTURUM_BULUNAMADI`) → öğrenci var mı (`404 OGRENCI_BULUNAMADI`)
2. **Kayıt zaten var mı → varsa `200` ve mevcut kayıt** (öğretmenin "gelmedi" düzeltmesi de korunur). Tek istisna:
   kayıt "gelmedi" düzeltmesiyse ve `zaman` **düzeltme zamanından sonraysa** öğrenci yeniden gelmiştir; kalan kontroller
   (3-4) yapılır, kayıt tekrar `geldi: true`, `kaynak: "kamera"` olur ve `201` döner (`YoklamaAlindi` olayı gider).
   `zaman` boşsa ya da düzeltmeden önceyse bu eski bir tanımanın tekrar gönderimidir, kayıt değişmez.
3. Derse kayıtlı mı (`422 DERSE_KAYITLI_DEGIL`) → rıza var mı (`422 RIZA_YOK`)
4. Zaman: ileri tarihli (`422 ZAMAN_GECERSIZ`), oturum başlangıcından önce (`422 ZAMAN_GECERSIZ`),
   oturum kapalı ve zaman bitişten sonra (`422 OTURUM_KAPALI`). Saat farkı için 2 dakika tolerans var.
   **Oturum kapanmış olsa da zaman oturum aralığındaysa kayıt kabul edilir** (çevrimdışı kuyruk).

Başarılı yeni kayıtta oturum grubuna `YoklamaAlindi` gider.

---

## Elle düzeltme

### `PUT /api/oturumlar/{id}/yoklama/{ogrenciId}`
**Kim:** panel · **Yetki:** JWT (kendi oturumu; açık ya da kapalı).

İstek: `{ "geldi": false, "kaynak": "elle" }` (`kaynak` isteğe bağlıdır ve yok sayılır).

Yanıt `200` `YoklamaKaydiDto`:
```json
{ "id": 166, "oturumId": 13, "ogrenciId": 1, "ogrenciNo": "1231600001", "adSoyad": "Ahmet Yılmaz",
  "zaman": "2026-12-01T11:44:02.685Z", "kaynak": "elle", "mesafe": 48.7, "geldi": false,
  "duzeltenOgretmenId": 1, "duzeltmeZamani": "2026-12-01T11:44:02.725977Z" }
```
- Kayıt **silinmez**: `geldi` değişir, `kaynak` `"elle"` olur, düzelten öğretmen ve zaman yazılır.
  Mevcut kayıttaki ilk `zaman` ve `mesafe` korunur (kanıt kaybolmaz).
- Kayıt yoksa oluşturulur (`geldi: false` için de: "gelmedi" kararı kayıt olarak durur).
- Rıza şartı yoktur (rızasız öğrenci böyle işaretlenir). Öğrenci derse kayıtlı olmalıdır.
- `geldi: true` → `YoklamaAlindi`, `geldi: false` → `YoklamaGeriAlindi` olayı gider.

Hatalar: `400 GECERSIZ_ISTEK` (`geldi` eksik), `404 OTURUM_BULUNAMADI`, `404 OGRENCI_BULUNAMADI`, `422 DERSE_KAYITLI_DEGIL`.

---

## Öğrenciler (kamera)

Kamera bilgisayarındaki kayıt ekranı (K4) içindir. **Yetki:** cihaz anahtarı. Öğrenci numarayla adreslenir.

### `POST /api/ogrenciler`
İstek (`Yoklama.Ortak.OgrenciKayitIstegi`):
```json
{ "ogrenciNo": "1231600031", "adSoyad": "Deniz Aksoy", "rizaVerildi": true, "rizaSurumu": "v1" }
```
Yanıt `201`, `Location: /api/ogrenciler/1231600031`:
```json
{ "id": 31, "ogrenciNo": "1231600031", "adSoyad": "Deniz Aksoy", "rizaTarihi": "2026-12-01T11:44:03.113236Z", "rizaSurumu": "v1" }
```
- `rizaTarihi` **sunucu saatinden** yazılır. `rizaVerildi: true` ise `rizaSurumu` zorunlu; `false` ise ikisi de `null` kalır.
- Ad soyaddaki fazla boşluklar düzenlenir (`"  Deniz   Aksoy "` → `"Deniz Aksoy"`).
- Aynı numara + aynı ad soyad tekrar gelirse `200` ve mevcut kayıt (rıza alanları değişmez; bunun için `PUT`).
- Aynı numara + farklı ad soyad: `409 OGRENCI_NO_KULLANIMDA`.

Yeni öğrenci hiçbir derse kayıtlı değildir; öğretmen panelden `POST /api/dersler/{id}/ogrenciler` ile ekler.

### `GET /api/ogrenciler/{ogrenciNo}`
Yanıt `200` `OgrenciDto` ya da `404 OGRENCI_BULUNAMADI`. Kayıt ekranında "bu numara kayıtlı mı" ve ad gösterimi için.

### `PUT /api/ogrenciler/{ogrenciNo}`
İstek (`Yoklama.Ortak.OgrenciGuncellemeIstegi`, tüm alanlar gönderilir):
```json
{ "adSoyad": "Deniz Aksoy", "rizaVerildi": false }
```
Yanıt `200`:
```json
{ "id": 31, "ogrenciNo": "1231600031", "adSoyad": "Deniz Aksoy", "rizaTarihi": null, "rizaSurumu": null }
```
- Rıza **ilk kez** verilince ya da **sürüm değişince** `rizaTarihi` sunucu saatinden yazılır; aynı sürümle tekrar
  onaylanınca ilk tarih korunur (ad düzeltmesi rıza tarihini sıfırlamaz).
- Rıza geri alınınca `rizaTarihi` ve `rizaSurumu` boşalır; bundan sonraki kamera kayıtları `RIZA_YOK` ile reddedilir.
  Geçmiş yoklama kayıtları kalır. Yüz verisinin silinmesi kamera tarafının işidir.

Hatalar: `400 GECERSIZ_ISTEK`, `404 OGRENCI_BULUNAMADI`.

### `DELETE /api/ogrenciler/{ogrenciNo}`
Yanıt `204`. Öğrenci, **ders kayıtları ve bütün yoklama kayıtları** silinir (KVKK, bkz. [Varsayımlar](#varsayımlar)).
Öğrencinin kayıtlı olduğu derslerde açık oturum varsa `OturumListesiDegisti` (`ogrenci_silindi`) gider.
Öğrenci yoksa `404 OGRENCI_BULUNAMADI`; kamera bunu "zaten silinmiş" sayabilir.

---

## Raporlar

**Kim:** panel · **Yetki:** JWT (kendi dersi). Hesap: **yalnızca kapalı oturumlar** ve **şu an derse kayıtlı öğrenciler**.
Katılım = `geldi: true` kaydı olan oturum. Kaydı olmayan ya da "gelmedi" olarak düzeltilen oturum devamsızlıktır.

### `GET /api/raporlar/ders/{id}`
```json
{
  "dersId": 1, "dersKod": "BLM301", "dersAd": "Veritabanı Yönetim Sistemleri", "toplamOturumSayisi": 4,
  "ogrenciler": [
    { "ogrenciId": 4, "ogrenciNo": "1231600004", "adSoyad": "Fatma Şahin", "katildigiOturumSayisi": 2, "devamsizlikSayisi": 2, "katilimYuzdesi": 50 },
    { "ogrenciId": 5, "ogrenciNo": "1231600005", "adSoyad": "Mustafa Çelik", "katildigiOturumSayisi": 1, "devamsizlikSayisi": 3, "katilimYuzdesi": 25 }
  ]
}
```
Örnek, oturum 13 henüz açıkken alındı: örnek verideki 4 kapalı oturum sayılır, açık oturum sayılmaz
(oturum 13 bitirilince `toplamOturumSayisi` 5 olur).
`katilimYuzdesi` 0-100, bir ondalık; kapalı oturum yoksa 0. Hatalar: `404 DERS_BULUNAMADI`.

### `GET /api/raporlar/ders/{id}/excel`
Yanıt `200`, `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`:
```
Content-Disposition: attachment; filename=BLM301_yoklama_2026-12-01.xlsx; filename*=UTF-8''BLM301_yoklama_2026-12-01.xlsx
```
- Dosya adı `{DersKodu}_yoklama_{yyyy-MM-dd}.xlsx` (tarih: Türkiye saatine göre bugün). Türkçe karakterli kodlar
  `filename*` (UTF-8) ile tam, `filename` ile ASCII olarak gelir; tarayıcılar `filename*`'ı kullanır.
  Panel başka bir adresten (CORS) bağlanıyorsa da başlık okunabilir: `Access-Control-Expose-Headers: Content-Disposition`.
- Sayfalar: **Özet** (öğrenci başına sayılar, API ile aynı), **Yoklama** (öğrenci × oturum), **Kayıtlar**
  (her kayıt: zaman, kaynak, mesafe, düzelten), **Oturumlar**.
- Tarih ve saatler **Europe/Istanbul**'a çevrilir ve gerçek tarih hücresidir (sıralanabilir). Öğrenci numaraları metindir.

Hatalar: `404 DERS_BULUNAMADI` (ProblemDetails, JSON).

---

## SignalR

**Adres:** `/hub/yoklama` · **Yetki:** JWT (`access_token` sorgu parametresi) · **Protokol:** JSON (camelCase, enumlar metin).

### Hub metotları (istemci çağırır)

| Metot | Parametre | Açıklama |
|---|---|---|
| `OturumaAboneOl` | `oturumId: number` | Oturumun grubuna katılır. Oturum öğretmenin değilse `HubException("Oturum bulunamadı.")`, kapalıysa `HubException("Oturum kapalı; ...")`. |
| `OturumdanAyril` | `oturumId: number` | Gruptan çıkar. |

- Yeniden bağlanınca (`onreconnected`) `OturumaAboneOl` **tekrar** çağrılmalı; grup üyeliği bağlantıya bağlıdır.
- Bağlantı adresindeki `?oturumId=` parametresi kullanılmaz; abonelik yalnızca metotla olur.

### Olaylar (sunucu gönderir)

| Olay | Ne zaman | Yük |
|---|---|---|
| `YoklamaAlindi` | Kamera yeni kayıt ekledi; öğretmen elle "geldi" işaretledi | `YoklamaAlindiOlayi`, `geldi: true` |
| `YoklamaGeriAlindi` | Öğretmen elle "gelmedi" işaretledi | `YoklamaAlindiOlayi`, `geldi: false` |
| `OturumListesiDegisti` | Açık oturumun dersinde öğrenci silindi / dersten çıkarıldı / derse eklendi | `OturumListesiDegistiOlayi` |
| `OturumBitti` | Oturum bitirildi (bir kez; zaten kapalıysa gönderilmez) | `OturumBittiOlayi` |

`YoklamaAlindiOlayi`:
```json
{ "id": 166, "oturumId": 13, "ogrenciId": 1, "ogrenciNo": "1231600001", "adSoyad": "Ahmet Yılmaz",
  "zaman": "2026-12-01T11:44:02.685Z", "kaynak": "kamera", "mesafe": 48.7, "geldi": true }
```

`OturumListesiDegistiOlayi`:
```json
{ "oturumId": 13, "neden": "ogrenci_silindi" }
```
`neden`: `"ogrenci_silindi" | "dersten_cikarildi" | "derse_eklendi"`. Panel bu olayı alınca
`GET /api/oturumlar/{oturumId}/yoklama` ile listeyi **yeniden çeker**. Gerçek değişiklik olmayan işlemler
(zaten kayıtlı öğrenciyi eklemek, derste olmayanı çıkarmak) olay göndermez.

`OturumBittiOlayi`:
```json
{ "oturumId": 13, "bitis": "2026-12-01T15:09:09.497423Z" }
```
Panel bu olayı alınca canlı ekranı kapatır ya da salt okunur yapar (başka sekmede ya da cihazda bitirilmiş olabilir).
Oturum bittikten sonra da aynı gruba olay gelebilir: çevrimdışı kuyruktan gelen (zamanı oturum aralığında) kayıtlar
`YoklamaAlindi`, kapalı oturumdaki elle düzeltmeler `YoklamaAlindi` / `YoklamaGeriAlindi` gönderir. Hâlâ abone olan
panel bunları geçmiş listeye işleyebilir.

Olayların şemaları `openapi.json`'da da vardır (`YoklamaAlindiOlayi`, `OturumListesiDegistiOlayi`, `OturumBittiOlayi`).

---

## Veri modeli

Tablo ve alan adları taslak şemadakiyle aynıdır; eklenen alanlar **kalın**. Bütün zamanlar UTC.

| Tablo | Alanlar | Kısıtlar |
|---|---|---|
| Ogretmen | Id, AdSoyad, Eposta, SifreHash | Eposta tekil (küçük harfle saklanır); SifreHash: ASP.NET Core PasswordHasher |
| Ders | Id, Kod, Ad, OgretmenId | Kod tekil |
| Ogrenci | Id, OgrenciNo, AdSoyad, RizaTarihi?, **RizaSurumu?** | OgrenciNo tekil |
| DersOgrenci | DersId, OgrenciId | Birleşik anahtar; öğrenci silinince silinir |
| Oturum | Id, DersId, Baslangic, Bitis?, Durum (`acik`/`kapali`) | Ders başına tek açık oturum (filtreli tekil indeks) |
| Yoklama | Id, OturumId, OgrenciId, Zaman, Kaynak (`kamera`/`elle`), Mesafe?, **Geldi**, **DuzeltenOgretmenId?**, **DuzeltmeZamani?** | (OturumId, OgrenciId) tekil; öğrenci ya da oturum silinince silinir |

---

## Varsayımlar

- **Öğrenci silinince** ders kayıtları ve **bütün yoklama kayıtları** da silinir (KVKK: kişisel verinin silinmesi).
  Silinen öğrenci raporlarda da görünmez; geçmiş oturumların sayıları buna göre değişir.
- **Dersten çıkarılan öğrencinin** o dersteki eski yoklama kayıtları silinmez, ama öğrenci derse kayıtlı olmadığı
  sürece oturum yoklama listesinde, özet sayılarda ve raporlarda görünmez. Yeniden eklenirse eski kayıtları yine görünür.
- **Elle düzeltme** kaydı silmez; yalnızca **son** düzeltme (kim, ne zaman) saklanır. İlk tanınma zamanı ve mesafe korunur.
- **Kameranın tekrar gönderimi** öğretmenin kararını değiştiremez: kayıt varsa olduğu gibi döner. Düzeltmeden
  **sonraki** bir tanıma ise yeni geliştir ve kaydı tekrar "geldi" yapar (düzelten öğretmen ve zamanı iz olarak kalır).
- **Rıza tarihi** her zaman sunucu saatinden yazılır; istemcinin saatine güvenilmez.
- **Raporlar** yalnızca kapalı oturumları sayar; açık (devam eden) oturum, bitirilene kadar rapora girmez.

---

## Bilinen sınırlamalar

- **Dönem ortasında derse eklenen öğrenci**, eklenmeden önceki oturumlarda devamsız sayılır. Şemada ders kayıt tarihi
  (`DersOgrenci.KayitTarihi`) yoktur. Düzeltmek için bu alan eklenip raporda öğrencinin kayıt tarihinden önceki
  oturumlar hesaptan çıkarılmalı.
- Elle düzeltmelerin **tam geçmişi** tutulmaz, yalnızca sonuncusu (bkz. Varsayımlar). Gerekirse ayrı bir
  `YoklamaDuzeltme` tablosu eklenir.
- Cihaz anahtarları **cihaz bazında değildir**: geçerli her anahtar bütün dersleri görür ve hangi kameranın
  gönderdiği kaydedilmez.
- JWT iptal edilemez; çıkış yapan öğretmenin token'ı süresi (varsayılan 8 saat) dolana kadar geçerlidir.
- Mesafe LBPH uzaklığıdır (küçük = daha emin). Model SFace'e geçerse anlamı tersine döner (benzerlik, büyük = daha emin);
  alanın adı ya da belgesi o zaman güncellenmeli.

---

## Değişiklikler

Taslaktan (iş bölümündeki şema ve uç listesi) sapmalar.

**Şema**
- `Yoklama.Geldi` (bool) eklendi: elle "gelmedi" düzeltmesi kaydı silmeden işaretler.
- `Yoklama.DuzeltenOgretmenId`, `Yoklama.DuzeltmeZamani` taslaktaki "düzeltmeyi yapan öğretmen ve zamanı"nın adları.
- `Ogrenci.RizaSurumu` eklendi: onaylanan rıza metninin sürümü (KVKK kanıtı; K4 `RizaMetni.Surum`).
- Öğrenci no uzunluğu (10) tek sabitte: `Yoklama.Ortak.OgrenciNoKurali.Uzunluk`. Veritabanı sütunu daha geniştir;
  kural değişirse migration gerekmez.

**Uçlar**
- `GET /api/oturumlar?dersId=` eklendi (geçmiş oturumlar; panelin çağırdığı yol). Ayrı "oturum detayı" ucu yok:
  detay `GET /api/oturumlar/{id}/yoklama`'dır.
- `GET /api/oturumlar/{id}/yoklama` düz kayıt listesi değil, `OturumYoklamaDto` döner: oturum, ders, dersin bütün
  öğrencileri (`geldi` alanıyla) ve özet sayılar.
- `GET /api/oturumlar/aktif` tek oturum değil **dizi** döner (birden fazla ders aynı anda açık olabilir).
- `POST /api/yoklama` gövdesinde **`oturumId` zorunlu** (çevrimdışı kuyruk için; oturum kapandıktan sonra "aktif" yoktur).
- Öğrenci uçları **id yerine öğrenci numarasıyla** adreslenir: `DELETE /api/ogrenciler/{ogrenciNo}`.
  Eklendi: `GET /api/ogrenciler/{ogrenciNo}`, `PUT /api/ogrenciler/{ogrenciNo}` (ad ve rıza).
- Eklendi: `POST /api/dersler/{id}/ogrenciler`, `DELETE /api/dersler/{id}/ogrenciler/{ogrenciId}`. Taslakta öğrenciyi
  derse ekleyen uç yoktu; olmasa kamerada kaydedilen öğrenci hiçbir yoklamaya giremezdi.
- `GET /api/dersler` ve `POST /api/dersler/{id}/ogrenciler` cihaz anahtarına da açık: kamera kayıt ekranında
  öğrencinin derslerini seçer (kamera zaten bütün dersleri görür). Oturum açma/bitirme, elle düzeltme ve dersten
  çıkarma yalnızca öğretmendedir.
- **`OgrenciKayitIstegi`'nde `RizaTarihi` yok**: rıza tarihi sunucu saatinden yazılır. K4'ün yerel modelindeki
  `RizaTarihi` (DateTime.Now) gönderilmez.
- `POST /api/oturumlar`, `POST /api/yoklama`, `POST /api/ogrenciler`, `POST /api/dersler/{id}/ogrenciler`: yeni kayıtta
  `201`, tekrar gönderimde `200`.
- Başkasının kaynağına erişim `403` değil **`404`** döner.
- Giriş yanıtına `sonGecerlilik` eklendi. `OgrenciDto`'ya `rizaSurumu`, `YoklamaKaydiDto`'ya `ogrenciNo`, `adSoyad`,
  `geldi`, `duzeltenOgretmenId`, `duzeltmeZamani` eklendi.
- Raporlar yalnızca kapalı oturumları ve şu an derse kayıtlı öğrencileri sayar; şema K3'ün `DersRaporOzetiDto`'sudur.

**Hatalar**
- ProblemDetails'e `kod`, `mesaj`, `traceId` eklendi. Ret kodları: 404 (yok), 409 (çakışma), 422 (kural).

**SignalR**
- Hub metotları: `OturumaAboneOl(oturumId)`, `OturumdanAyril(oturumId)`. Adresteki `?oturumId=` kullanılmaz.
- `YoklamaAlindi` yüküne `geldi` eklendi. Yeni olaylar: `YoklamaGeriAlindi` (elle "gelmedi"; panel `YoklamaAlindi`
  ile her satırı "geldi" yaptığı için ayrı olay), `OturumListesiDegisti` (öğrenci listesi değişti, listeyi yeniden çek),
  `OturumBitti` (oturum kapandı).

**Güvenlik ve işletim**
- `POST /api/auth/giris` için IP başına hız sınırı; aşılınca `429 COK_FAZLA_DENEME` (taslakta yoktu).
- Swagger arayüzü ve `/swagger/v1/swagger.json` yalnızca Development'ta varsayılan olarak açık (`Swagger:Acik`).
- CORS yanıtı `Content-Disposition` başlığını açar (Excel dosya adı).
