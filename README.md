# Yoklama Sistemi

C# ve Windows Forms ile yazılmış, kamera üzerinden yüz tanıyan bir yoklama uygulaması.
Yüz bulma için OpenCV Haar Cascade, tanıma için LBPH algoritması ([Emgu CV](https://www.emgu.com/) üzerinden) kullanılır.

## Gereksinimler

- Windows 10/11 (64 bit)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Bir web kamerası

## Çalıştırma

### Tek tıkla (önerilen)

Ana klasördeki **`Yoklama Sistemi.cmd`** dosyasına çift tıkla. Başlatıcı (`YoklamaSistemi.exe`) açılır ve sırayla:

1. Sunucuyu, kamera programını ve öğretmen programını derler,
2. Sunucuyu arka planda başlatır ve `http://localhost:5000` hazır olana kadar bekler,
3. Kamera ekranını ve öğretmen ekranını açar.

Sonra saatin yanındaki simgeye iner (sağ tık: ekranı yeniden aç, web paneli, kayıtlar, hepsini kapat).
Kamera ve öğretmen ekranı kapanınca sunucuyu da kapatır. Zaten açık olan sunucu ya da ekranı ikinci kez açmaz.
Bir adım başarısız olursa kayıtlar `%TEMP%\YoklamaSistemi.log` dosyasındadır.
İlk açılışta başlatıcı da derlendiği için biraz sürer.

### Ayrı ayrı

```
cd Yoklama.Api && dotnet run                      # sunucu (önce bu)
dotnet run --project WindowsFormsApp56            # kamera programı
dotnet run --project Yoklama.Ogretmen             # öğretmen programı
cd Yoklama.Panel && npm run dev                   # web panel (isteğe bağlı)
```

İlk çalıştırmada gerekli NuGet paketleri (Emgu CV) otomatik indirilir.

### Öğretmen programı (`Yoklama.Ogretmen`)

Web paneldeki temel işlerin Windows Forms karşılığı; kamera programıyla aynı görünümü kullanır.

- **Giriş**: öğretmen e-postası ve şifresi (geliştirme: `selin.karaca@ornek.edu.tr` / `Yoklama2026!`).
- **Derslerim**: her ders bir kart; **Oturumu Başlat**, açık oturum varsa **Canlı Ekrana Git**, **Rapor** (Excel indirir).
- **Canlı oturum**: gelen/toplam sayacı, öğrenci listesi (Tümü / Geldi / Gelmedi, arama), satırdan **Geldi İşaretle / Geri Al**,
  sağda **Son gelenler** ve gelişte sağ altta bildirim, **Oturumu Bitir**. **← Derslerim** (ya da Esc) oturumu kapatmadan geri döner.
- Liste 3 saniyede bir sunucudan yenilenir (SignalR gerekmez). Sunucu adresi programın yanındaki `ogretmen.json`'da.

## Kullanım

Kamera programının ana ekranı:

- **Üstte**: oturum ve sunucu durum rozetleri, **Öğrenciler** ve **Ayarlar** düğmeleri.
- **Solda**: kamera görüntüsü. Yüzler köşeli çerçeveyle (yeşil: tanındı, kırmızı: tanınmadı) ve altında isim etiketiyle gösterilir;
  yoklamaya işlenen öğrenci için "Hoş geldin" bildirimi çıkar. Altında **Kamerayı Başlat** ve **Yüz tanıma** anahtarı.
- **Sağda**: **Ders oturumu** (oturum seçimi, **Tanınanları yoklamaya gönder** anahtarı), **Bu derse gelen** sayacı ve **Son gelenler**.
- **Ayarlar** penceresi: test modu, eşik, **Modeli Yeniden Eğit** ve gönderim kaydı.

1. Öğrencileri **Öğrenciler** ekranından kaydet (aşağıda). Yüz yalnızca bu ekrandan, açık rıza onayıyla kaydedilir.
2. **Kamerayı Başlat**'a bas, **Yüz tanıma**'yı aç. Tanınan öğrencinin adı yüzün altında görünür.
3. Model kayıt ve silmeden sonra kendiliğinden eğitilir. Elle eğitmek gerekirse **Ayarlar → Modeli Yeniden Eğit**'e bas.

Sayaç yalnızca bu kameradan gelenleri sayar; öğretmenin elle işaretledikleri öğretmen ekranında görünür.

Kaydedilen yüzler, programın çalıştığı klasördeki `TrainedFaces` klasörüne `{öğrenci no}_1.png`, `{öğrenci no}_2.png` ... şeklinde kaydedilir. Program her açıldığında bu resimlerle tekrar eğitilir.

> Eski "Kişi adı / Yüzü Kaydet" alanları kaldırıldı: rıza almadan ve isimle yüz kaydediyordu (KVKK). Önceden bu yolla kaydedilmiş `Isim_1.png` gibi dosyalar varsa `TrainedFaces` klasöründen silinmeli.

### Öğrenci kaydı

1. **Öğrenciler**'e, açılan listede **Yeni Öğrenci Kaydı**'na bas.
2. Öğrenci numarasını (10 haneli rakam; kural `Yoklama.Ortak/OgrenciNoKurali.cs`'te, API ile aynı) ve ad soyadı yaz.
3. Rıza metnini oku ve **Okudum, onaylıyorum** kutusunu işaretle.
4. Sağdaki **Gireceği dersler** listesinden öğrencinin derslerini işaretle (dersler sunucudan gelir).
5. **Kaydı Başlat**'a bas. Ekrandaki yönlendirmeye göre başını hafifçe çevir; 15 kare otomatik alınır.

Kayıt sırasında çıkabilecek uyarılar:

- **Kadrajda tek kişi olmalı**: Kamerada hiç yüz yok ya da birden fazla yüz var.
- **Biraz yaklaşın**: Yüz kaydedilemeyecek kadar küçük görünüyor.
- **Görüntü bulanık, sabit durun**: Görüntü net değil, kıpırdamadan bekle.

**İptal**'e basılırsa ya da pencere kapatılırsa o ana kadar alınan kareler silinir, kayıt oluşmaz.

Kaydedilen yüzlerin dosya adı öğrenci numarasıdır (ör. `1231602057_1.png`). Öğrenci bilgileri ve rıza kaydı `TrainedFaces/ogrenciler.json` dosyasında tutulur.

Öğrenci, sunucuya da kaydedilir (`POST /api/ogrenciler`; yüz görüntüleri gönderilmez, yalnızca no, ad soyad ve rıza sürümü).
Seçilen derslere de yazılır (`POST /api/dersler/{id}/ogrenciler`; önce öğrenci, sonra ders kaydı gider).
Sunucu kapalıysa bunlar gönderim kuyruğunda bekler. Program her açılışta yereldeki öğrencileri sunucuya yeniden bildirir;
sunucu aynı kaydı tekrar oluşturmaz.

Kayıtlı bir öğrenciyi sonradan derse eklemek için **Öğrenciler** listesinde seç ve **Derslere Ekle...**'ye bas.
Listedeki **Dersler** sütunu sunucudaki ders kayıtlarını gösterir; `*` henüz gönderilmemiş (kuyrukta bekleyen) kayıttır.
Öğretmen de panelden ekleyebilir (Derslerim → Öğrenci Listesi). Dersten çıkarma yalnızca panelden yapılır.

### Öğrenci silme (KVKK)

**Öğrenciler** listesinde öğrenciyi seç, **Seçili Öğrenciyi Sil**'e bas ve onayla. Sırasıyla:

1. Öğrencinin bütün yüz görüntüleri (`{no}_*.png`) silinir.
2. Öğrenci kaydı ve rıza bilgisi `ogrenciler.json`'dan silinir.
3. Sunucudaki kayıt silinir (`DELETE /api/ogrenciler/{no}`): öğrenci, ders kayıtları ve **bütün yoklama geçmişi**.
   Sunucu kapalıysa silme kuyrukta bekler ve sunucuya ulaşılınca yapılır; öğrencinin henüz gönderilmemiş yoklamaları iptal edilir.
4. Tanıma modeli kalan yüzlerle yeniden eğitilir; öğrenci artık tanınmaz.

Bir yüz dosyası silinemezse (başka program kullanıyorsa) kayıt silinmez ve hata gösterilir; silme tekrar denenebilir.

### Yoklama alma (sunucuya gönderme)

Kamera, tanıdığı öğrenciyi `Yoklama.Api` sunucusuna gönderir; öğretmen panelindeki canlı oturum ekranında öğrenci anında **Geldi** olur.

1. Sunucuyu çalıştır ve öğretmen programından (ya da web panelden) derste **oturum başlat**.
2. Ana ekranın sağındaki **Ders oturumu** kartında açık oturumu seç. Liste 20 saniyede bir kendiliğinden yenilenir;
   seçili oturum kapanır ve tek açık oturum kalırsa ona geçilir. Beklemeden yenilemek için **Yenile**'ye bas.
3. **Tanınanları yoklamaya gönder** anahtarını aç (tanıma da açılır) ve **Kamerayı Başlat**'a bas.

- Öğrenci, yanlış tanımaya karşı **5 kare üst üste** tanınınca gönderilir; bir oturumda her öğrenci bir kez gönderilir.
- Yalnızca öğrenci numarasıyla (10 hane) kaydedilmiş yüzler gönderilir; eski (artık kaldırılmış) **Yüzü Kaydet** ile isimle kaydedilenler gönderilmez.
- Sonuçlar **Ayarlar → Gönderim kaydı** listesinde görünür: `✓ geldi`, `= zaten kayıtlı`, `+` öğrenci sunucuya kaydedildi,
  `−` öğrenci sunucudan silindi, `✗` ret (rıza yok, derse kayıtlı değil...).
- Sunucuya giden her iş (yoklama, öğrenci kaydı, öğrenci silme) `TrainedFaces/gonderilecekler.json` kuyruğuna yazılır
  ve eklenme sırasıyla gönderilir. Sunucuya ulaşılamazsa her saniye tekrar denenir; program kapatılsa da kuyruk kalır,
  bir sonraki açılışta gönderilir. Yoklamada gönderilen zaman gerçek tanıma anıdır.
- Kuyruk dosyası bozulursa `.bozuk` uzantısıyla kenara alınır, program boş kuyrukla açılır ve uyarı gösterir.

Sunucu adresi ve cihaz anahtarı programın yanındaki `sunucu.json` dosyasındadır (varsayılan: geliştirme sunucusu):

```json
{ "adres": "http://localhost:5000", "cihazAnahtari": "gelistirme-cihaz-anahtari" }
```

Öğrencinin yoklaması kabul edilmek için derse eklenmiş olmalı (bkz. Öğrenci kaydı).

### Tanıma ekranı

Tanınan öğrencinin altında ad soyadı ve uzaklık görünür, ör. `Ayşe Kaya (52)`.
Adı `ogrenciler.json`'da bulunmayan kişilerde (ör. eski, kaldırılmış **Yüzü Kaydet** ile kaydedilenler) dosya adındaki isim ya da numara görünür.
Eşiği geçemeyen yüzler kırmızı çerçeveyle `Bilinmiyor` olarak gösterilir.

**Ayarlar → Test modu** doğruluk testi içindir (`docs/test-verisi/dogruluk-test-plani.md`):

- Ad yerine öğrenci numarası gösterilir: `9000000001 (52)`
- `Bilinmiyor` durumunda da en yakın öğrenci no ve uzaklık yazılır: `Bilinmiyor (9000000004, 93)`

Böylece eşik analizinde 80'in üstündeki eşikler (90–120) de hesaplanabilir.

## Ayar

Tanıma hassasiyeti **Ayarlar → Eşik (uzaklık)** kutusundan ayarlanır (varsayılan `80`, `Classifier_Train.cs` içindeki `Threshold`).
Kutudaki değer program kapanınca kaydedilmez; kalıcı değişiklik için `Threshold` değerini değiştir:

- Yabancılar tanıdık biri olarak görünüyorsa değeri **düşür**.
- Tanıdık kişiler "Bilinmiyor" çıkıyorsa değeri **yükselt**.

Öğrenci kaydı `Kayit/OgrenciKayitForm.cs` dosyasındaki sabitlerle ayarlanır:

| Sabit | Varsayılan | Anlamı |
|---|---|---|
| `HedefKareSayisi` | `15` | Bir öğrenci için alınan yüz karesi sayısı |
| `MinYuzBoyutu` | `120` | Kaydedilecek yüzün en küçük genişliği ve yüksekliği (piksel) |
| `KareAraligiMs` | `300` | İki kare arasındaki en kısa süre (ms) |
| `BulaniklikEsigi` | `60.0` | Bu değerin altındaki kareler bulanık sayılır |

Sürekli "bulanık" uyarısı çıkıyorsa `BulaniklikEsigi` değerini **düşür**, sallanan görüntüler kaydediliyorsa **yükselt**.

## Proje yapısı

| Dosya | Görevi |
|---|---|
| `Form1.cs` | Ana ekran: kamera, oturum, sayaç, son gelenler, ayarlar |
| `Tema.cs` | Ortak renkler, yazı tipleri, düğme stilleri ve başlık çubuğu (öğretmen programı ve başlatıcı da kullanır) |
| `Arayuz/Bilesenler.cs` | Çizilen bileşenler: kart, rozet, anahtar, ilerleme çubuğu, kamera görüntüsü, son gelenler listesi, avatar |
| `BusinessRecognition.cs` | Karede yüz bulma, ekrana yazılacak etiketi (ad / test modu) oluşturma |
| `Classifier_Train.cs` | Yüz kaydetme, LBPH eğitimi ve tanıma |
| `TanimaSonucu.cs` | Tanıma sonucu: en yakın kişi, uzaklık, eşiği geçti mi |
| `haarcascade_frontalface_default.xml` | OpenCV yüz bulma modeli |
| `Kayit/OgrenciKayitForm.cs` | Öğrenci kayıt ekranı: bilgi ve rıza alma, yüz yakalama |
| `Kayit/OgrenciKayitIstegi.cs` | Öğrenci bilgileri ve rıza durumu |
| `Kayit/IOgrenciServisi.cs` | Öğrenci kayıtlarına erişim arayüzü |
| `Kayit/YerelOgrenciServisi.cs` | Öğrenci kayıtlarını `ogrenciler.json` dosyasında tutar |
| `Kayit/RizaMetni.cs` | KVKK açık rıza metni ve sürümü |
| `Kayit/OgrenciListesiForm.cs` | Öğrenci listesi: yeni kayıt ve silme |
| `Kayit/OgrenciSilici.cs` | Öğrenciyi yüz görüntüleriyle birlikte siler, modeli yeniden eğitir |
| `Kayit/DersSecimPaneli.cs` | Sunucudaki dersleri listeleyip seçtiren bölüm (kayıt ekranı ve "Derslere Ekle") |
| `Kayit/DersSecimForm.cs` | Kayıtlı öğrenciyi derslere ekleme penceresi |
| `Sunucu/SunucuAyarlari.cs` | `sunucu.json`'dan sunucu adresi ve cihaz anahtarı |
| `Sunucu/YoklamaIstemcisi.cs` | Sunucu uçları: açık oturumlar, yoklama gönderme, öğrenci kaydetme/silme |
| `Sunucu/GidenKutusu.cs` | Sunucuya gidecek işlerin diskte saklanan sırası (çevrimdışı kuyruk) |
| `Sunucu/YoklamaGonderici.cs` | Art arda tanıma şartı, oturum başına tek yoklama |
| `Sunucu/SunuculuOgrenciServisi.cs` | Öğrenci kaydını/silmeyi yerelde yapar, sunucuya kuyruk üzerinden iletir |

Diğer projeler:

| Klasör | Görevi |
|---|---|
| `Yoklama.Api` | Sunucu (ASP.NET Core, SQLite) |
| `Yoklama.Ortak` | Sunucu ve programların ortak modelleri ve kuralları |
| `Yoklama.Panel` | Öğretmen web paneli (React) |
| `Yoklama.Ogretmen` | Öğretmen masaüstü programı (Windows Forms) |
| `Yoklama.Baslatici` | Tek tıkla başlatıcı (`YoklamaSistemi.exe`); ana klasördeki `Yoklama Sistemi.cmd` bunu açar |

## Bilinen eksikler

- Canlılık kontrolü yok: telefondaki fotoğrafla tanınmak mümkün (doğruluk testinde ölçülüyor).
- Kamera bilgisayarında rıza geri alma ya da ad düzeltme ekranı yok (sunucuda `PUT /api/ogrenciler/{no}` hazır).
- Sunucuda aynı numara başka bir adla kayıtlıysa öğrenci sunucuya kaydedilemez (`OGRENCI_NO_KULLANIMDA`); Gönderimler listesinde `✗` ile görünür, elle düzeltilmeli.
