# Yoklama.Panel — Öğretmen Paneli (K3)

Yoklama Sistemi projesinin **K3 (Öğretmen Paneli)** bileşenidir. React, Vite ve TypeScript ile geliştirilmiştir.

## Kapsam (K3 Sorumlulukları)

- **Öğretmen Girişi (`POST /api/auth/giris`):** JWT tabanlı kimlik doğrulama; her öğretmen yalnızca kendisine tanımlı dersleri görür.
- **Ders Listesi ve Oturum Yönetimi (`GET /api/dersler`, `GET /api/dersler/{id}/ogrenciler`, `POST /api/oturumlar`, `POST /api/oturumlar/{id}/bitir`):** Derse kayıtlı öğrencilerin ve KVKK açık rıza durumlarının görüntülenmesi, yeni yoklama oturumu başlatma ve açık oturumu sonlandırma.
- **Canlı Oturum Ekranı (`/hub/yoklama` — `YoklamaAlindi`):** Oturum açıldığında dersin öğrencileri *Gelmedi* olarak listelenir; SignalR üzerinden gelen `YoklamaAlindi` olaylarıyla sayfa yenilenmeden anlık olarak *Geldi* durumuna, saat ve mesafe bilgisiyle güncellenir.
- **Elle Düzeltme ve Geçmiş Oturumlar (`GET /api/oturumlar/{id}/yoklama`, `PUT /api/oturumlar/{id}/yoklama/{ogrenciId}`):** Yanlış tanımayı geri alma, KVKK rızası olmayan veya kamerada tanınmayan öğrencileri *Elle* olarak işaretleme ve geçmiş oturumları ders bazında inceleme.

> **Not:** Raporlama ve Excel'e aktarma ekranları (`GET /api/raporlar/ders/{id}`, `GET /api/raporlar/ders/{id}/excel`) iş bölümüne göre **K4** kapsamındadır. `src/api/swagger-types.d.ts`, `src/App.tsx` ve `src/components/UstMenu.tsx` içinde K4 entegrasyon noktaları hazır bırakılmıştır.

## Kurulum ve Çalıştırma

Gereksinim: Node.js 18+

```powershell
cd Yoklama.Panel
npm install
npm run dev
```

Tarayıcıda `http://localhost:5173` adresinden açılır.

## Sahte Veri (Mock) ve Gerçek Sunucu (API) Modları

Sunucu (`Yoklama.Api` — K2) hazır olmadan geliştirme ve demo yapılabilmesi için panel doğrudan `../docs/test-verisi/ornek-veri.json` dosyasını okuyan **Sahte Veri Modu** ile birlikte gelir:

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
