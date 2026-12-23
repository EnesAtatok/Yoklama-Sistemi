# Yoklama.Panel — Öğretmen Paneli (K3)

Yoklama Sistemi projesinin **K3 (Öğretmen Paneli)** bileşenidir. React, Vite ve TypeScript ile geliştirilmiştir.

## Kapsam (K3 Sorumlulukları)

- **Öğretmen Girişi (`POST /api/auth/giris`):** JWT tabanlı kimlik doğrulama; her öğretmen yalnızca kendisine tanımlı dersleri görür.
- **Ders Listesi ve Oturum Yönetimi (`GET /api/dersler`, `GET /api/dersler/{id}/ogrenciler`, `POST /api/oturumlar`, `POST /api/oturumlar/{id}/bitir`):** Derse kayıtlı öğrencilerin ve KVKK açık rıza durumlarının görüntülenmesi, yeni yoklama oturumu başlatma ve açık oturumu sonlandırma.
- **Derse Öğrenci Ekleme / Çıkarma (`POST /api/dersler/{id}/ogrenciler`, `DELETE /api/dersler/{id}/ogrenciler/{ogrenciId}`):** Derslerim → **Öğrenci Listesi** penceresinden, kamera bilgisayarında kaydedilmiş öğrenci numarasıyla derse eklenir ya da dersten çıkarılır. Dersten çıkarmak eski yoklama kayıtlarını silmez.
- **Müdür Paneli (`/api/mudur/...`):** Müdür hesabıyla girilince derslere öğretmen atama ve yeni ders oluşturma ekranı açılır (yalnızca API modu).
- **Canlı Oturum Ekranı (`/hub/yoklama` — `YoklamaAlindi`, `YoklamaGeriAlindi`, `OturumListesiDegisti`, `OturumBitti`):** Oturum açıldığında dersin öğrencileri *Gelmedi* olarak listelenir; SignalR üzerinden gelen `YoklamaAlindi` olaylarıyla sayfa yenilenmeden anlık olarak *Geldi* durumuna, saat ve mesafe bilgisiyle güncellenir.
- **Elle Düzeltme ve Geçmiş Oturumlar (`GET /api/oturumlar/{id}/yoklama`, `PUT /api/oturumlar/{id}/yoklama/{ogrenciId}`):** Yanlış tanımayı geri alma, KVKK rızası olmayan veya kamerada tanınmayan öğrencileri *Elle* olarak işaretleme ve geçmiş oturumları ders bazında inceleme.

> **Not:** Raporlama ve Excel'e aktarma ekranları (`GET /api/raporlar/ders/{id}`, `GET /api/raporlar/ders/{id}/excel`) iş bölümüne göre **K4** kapsamındadır. `src/api/swagger-types.d.ts`, `src/App.tsx` ve `src/components/UstMenu.tsx` içinde K4 entegrasyon noktaları hazır bırakılmıştır.

## Kurulum ve Çalıştırma

Gereksinim: Node.js 20+

```powershell
cd Yoklama.Panel
npm install
npm run dev
```

Tarayıcıda `http://localhost:5173` adresinden açılır.

## Sahte Veri (Mock) ve Gerçek Sunucu (API) Modları

Sunucu (`Yoklama.Api` — K2) hazır olmadan geliştirme ve demo yapılabilmesi için panel doğrudan `../docs/test-verisi/ornek-veri.json` dosyasını okuyan **Sahte Veri Modu** ile birlikte gelir:

- Sahte veri modu **yalnızca `npm run dev` ile** vardır. Yayın derlemesi (`npm run build`) `.env` ne derse desin gerçek sunucuya bağlanır ve mod seçiciyi göstermez.
- Giriş ekranının üstündeki seçiciden **Sahte Veri Modu** veya **Gerçek Sunucu (API)** seçilebilir.
- Varsayılan davranışı ortam değişkeniyle sabitlemek için `.env.example` dosyasını `.env` olarak kopyalayıp `VITE_VERI_KAYNAGI=api` ve `VITE_API_PROXY_TARGET=http://localhost:5000` değerlerini düzenleyebilirsiniz.
- Sahte veri modunda örnek öğretmen hesapları:
  - `selin.karaca@ornek.edu.tr` (`BLM301`, `BLM305`)
  - `kemal.turkmen@ornek.edu.tr` (`BLM311`)
  - *(Şifre alanına herhangi bir değer girilebilir.)*

## Swagger'dan TypeScript Tiplerini Güncelleme

K2 sunucusu çalışırken OpenAPI/Swagger şemasından tipleri otomatik üretmek için:

```powershell
npm run api:tipler
```

## Yayın Derlemesi (`Yoklama.Api/wwwroot`)

Mimari karara göre yayında React derlemesi API'nin `wwwroot` klasöründen sunulur:

```powershell
npm run build
```

Üretilen `Yoklama.Panel/dist` içeriği doğrudan `Yoklama.Api/wwwroot` klasörüne kopyalanarak tek adres üzerinden çalıştırılabilir.

## Raporlar (K4)

Ders bazında devamsızlık raporu, öğrenci devam detayı ve Excel'e aktarma. Üst menüde **Raporlar**.

| Sayfa | Adres | Kullanılan uçlar |
|---|---|---|
| Ders raporu | `/raporlar?dersId={id}` | `GET /api/raporlar/ders/{id}`, Excel için `GET /api/raporlar/ders/{id}/excel` |
| Öğrenci devam detayı | `/raporlar/ders/{dersId}/ogrenci/{ogrenciId}` | `GET /api/oturumlar?dersId={id}` ve her oturum için `GET /api/oturumlar/{id}/yoklama` |

K2'de öğrenci bazında rapor ucu yoktur; detay sayfası bu iki uçtan türetilir.

### Hesap kuralları

API'deki `RaporServisi` ile aynıdır; sahte veri modu da aynı kurallarla hesaplar:

- Yalnızca **kapalı** oturumlar sayılır. Açık oturum bitirilince rapora girer (detayda *Devam ediyor* olarak görünür, sayılmaz).
- Yalnızca **şu an derse kayıtlı** öğrenciler sayılır.
- Katılım, *geldi* kaydı olan oturumdur. Kaydı olmayan ya da *gelmedi* diye düzeltilen oturum devamsızlıktır.
- Katılım yüzdesi bir ondalık ve **yarıyı çifte yuvarlama** ile hesaplanır (`yuvarlaCift`). K2 C#'ta `Math.Round` kullanır ve .NET yarıyı çifte yuvarlar (2,25 → 2,2); JavaScript'in `Math.round`'u ise yukarı yuvarlar (2,3). Böylece sahte mod ile API'nin sayıları birebir aynıdır.

### Devamsızlık uyarısı

API'de devamsızlık sınırı yoktur; bu, panel tarafında gösterilen bir uyarıdır ve hiçbir kaydı değiştirmez. Devamsızlık oranı %30'u aşarsa **Sınırı aştı**, %20 ve üzerindeyse **Sınıra yakın** rozeti çıkar. Sınırlar yalnızca `src/utils/raporAyarlari.ts` dosyasındadır.

### Excel'e aktarma

- **Gerçek Sunucu (API):** K2'nin ürettiği `.xlsx` (Özet, Yoklama, Kayıtlar, Oturumlar sayfaları). Dosya adı `Content-Disposition` başlığından alınır; okunamazsa `{DersKodu}_yoklama_{yyyy-MM-dd}.xlsx`.
- **Sahte Veri Modu:** aynı özetin **CSV** dosyası (`{DersKodu}_yoklama_{yyyy-MM-dd}.csv`). Panelde `.xlsx` üretmek yeni bir bağımlılık gerektirirdi; CSV (UTF-8 BOM, `;` ayraç, ondalık virgül) Türkçe Excel'de doğrudan açılır.

### Bilinmesi gerekenler

- **Düzeltme notu** (ör. *Gelmedi olarak düzeltildi: Siz, 01.12.2026 15:41*) yalnızca API modunda görünür. Sahte veri düzeltme bilgisini tutmaz; *gelmedi* düzeltmesi kaydı siler.
- Öğrenci detayının adresinde **`ogrenciNo` değil `ogrenciId`** kullanılır: öğrenci numarası kişisel veridir (KVKK) ve tarayıcı geçmişine ya da sunucu loglarına düşmemelidir. API'nin elle düzeltme ucu ve rapor satırları da `ogrenciId` ile çalışır.
- Rapor tipleri `swagger-types.d.ts`'te değil `src/api/raporTipleri.ts`'tedir, çünkü `npm run api:tipler` o dosyayı baştan yazar.

### Dosyalar

K4'ün kodu ayrı dosyalardadır:

| Dosya | İçerik |
|---|---|
| `src/api/raporTipleri.ts` | Rapor ve öğrenci detayı tipleri (K2'nin `RaporDtolari.cs` alanlarıyla aynı) |
| `src/api/raporEsleyici.ts` | API yanıtı eşleyicileri |
| `src/api/raporIstemci.ts` | `raporServisi`: ders raporu, Excel/CSV indirme, öğrenci devam detayı |
| `src/utils/dosya.ts` | `Content-Disposition` çözme, dosya indirme, yedek dosya adı |
| `src/utils/raporAyarlari.ts` | Devamsızlık sınırları |
| `src/components/DevamsizlikRozeti.tsx` | Sınır rozeti |
| `src/pages/RaporlarSayfasi.tsx`, `RaporlarSayfasi.css` | Ders raporu sayfası ve iki rapor sayfasının stilleri |
| `src/pages/OgrenciRaporSayfasi.tsx` | Öğrenci devam detayı sayfası |

K3 dosyalarındaki değişiklikler:

- `src/api/istemci.ts`: `apiIstek` ikiye ayrıldı. `apiYanitAl` isteği gönderir, hata mesajını okur ve yanıtı döner; `apiIstek` onu çağırıp JSON'u çözer (davranışı aynıdır). Excel indirme gövdeyi JSON değil Blob olarak okumak zorundadır; bu ayrım sayesinde taban adres, `Authorization` başlığı ve hata okuma kopyalanmadan kullanılır. Ayrıca `apiIstek` ve `mockDbOku` export edildi.
- `src/api/mappers.ts`: `sayiAl` ve `metinAl` export edildi.
- `src/App.tsx`: `/raporlar` ve `/raporlar/ders/:dersId/ogrenci/:ogrenciId` rotaları.
- `src/components/UstMenu.tsx`: **Raporlar** bağlantısı.

Panel dışında: `Yoklama.Api/Servisler/ExcelServisi.cs` içinde sütun genişlikleri içeriğe göre genişletilir (Özet sayfasındaki etiketler kesiliyordu).
