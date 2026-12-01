# Yoklama Sistemi

C# ve Windows Forms ile yazılmış, kamera üzerinden yüz tanıyan bir yoklama uygulaması.
Yüz bulma için OpenCV Haar Cascade, tanıma için LBPH algoritması ([Emgu CV](https://www.emgu.com/) üzerinden) kullanılır.

## Gereksinimler

- Windows 10/11 (64 bit)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Bir web kamerası

## Çalıştırma

```
cd WindowsFormsApp56
dotnet run
```

İlk çalıştırmada gerekli NuGet paketleri (Emgu CV) otomatik indirilir.

## Kullanım

1. Kişinin adını yaz.
2. **Kamerayı Başlat**'a bas.
3. Kameraya bak ve başını hafifçe çevirerek **Yüzü Kaydet**'e 10-20 kez bas.
4. **Eğit**'e bas. Tanıma otomatik açılır ve yüzün üstünde isim görünür.
5. Diğer kişiler için aynı adımları tekrarla, ardından yeniden **Eğit**'e bas.

Kaydedilen yüzler, programın çalıştığı klasördeki `TrainedFaces` klasörüne `Isim_1.png`, `Isim_2.png` ... şeklinde kaydedilir. Program her açıldığında bu resimlerle tekrar eğitilir.

### Öğrenci kaydı

1. **Öğrenciler (kayıt / silme)**'ye, açılan listede **Yeni Öğrenci Kaydı**'na bas.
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

**Öğrenciler (kayıt / silme)** listesinde öğrenciyi seç, **Seçili Öğrenciyi Sil**'e bas ve onayla. Sırasıyla:

1. Öğrencinin bütün yüz görüntüleri (`{no}_*.png`) silinir.
2. Öğrenci kaydı ve rıza bilgisi `ogrenciler.json`'dan silinir.
3. Sunucudaki kayıt silinir (`DELETE /api/ogrenciler/{no}`): öğrenci, ders kayıtları ve **bütün yoklama geçmişi**.
   Sunucu kapalıysa silme kuyrukta bekler ve sunucuya ulaşılınca yapılır; öğrencinin henüz gönderilmemiş yoklamaları iptal edilir.
4. Tanıma modeli kalan yüzlerle yeniden eğitilir; öğrenci artık tanınmaz.

Bir yüz dosyası silinemezse (başka program kullanıyorsa) kayıt silinmez ve hata gösterilir; silme tekrar denenebilir.

### Yoklama alma (sunucuya gönderme)

Kamera, tanıdığı öğrenciyi `Yoklama.Api` sunucusuna gönderir; öğretmen panelindeki canlı oturum ekranında öğrenci anında **Geldi** olur.

1. Sunucuyu çalıştır (`cd Yoklama.Api && dotnet run`) ve öğretmen panelinden derste **oturum başlat**.
2. Ana ekranın sağındaki **Yoklama (sunucu)** bölümünde **Oturumları Yenile**'ye bas, açık oturumu seç (tek açık oturum varsa kendiliğinden seçilir).
3. **Tanınanları yoklamaya gönder** kutusunu işaretle (tanıma da açılır) ve **Kamerayı Başlat**'a bas.

- Öğrenci, yanlış tanımaya karşı **5 kare üst üste** tanınınca gönderilir; bir oturumda her öğrenci bir kez gönderilir.
- Yalnızca öğrenci numarasıyla (10 hane) kaydedilmiş yüzler gönderilir; eski **Yüzü Kaydet** ile isimle kaydedilenler gönderilmez.
- Sonuçlar **Gönderimler** listesinde görünür: `✓ geldi`, `= zaten kayıtlı`, `+` öğrenci sunucuya kaydedildi,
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

Tanınan öğrencinin üstünde ad soyadı ve uzaklık görünür, ör. `Ayse Kaya (52)` (Türkçe harfler ekranda ASCII'ye çevrilir).
Adı `ogrenciler.json`'da bulunmayan kişilerde (ör. eski **Yüzü Kaydet** ile kaydedilenler) dosya adındaki isim ya da numara görünür.
Eşiği geçemeyen yüzler kırmızı çerçeveyle `Bilinmiyor` olarak gösterilir.

**Test modu** kutusu doğruluk testi içindir (`docs/test-verisi/dogruluk-test-plani.md`):

- Ad yerine öğrenci numarası gösterilir: `9000000001 (52)`
- `Bilinmiyor` durumunda da en yakın öğrenci no ve uzaklık yazılır: `Bilinmiyor (9000000004, 93)`

Böylece eşik analizinde 80'in üstündeki eşikler (90–120) de hesaplanabilir.

## Ayar

Tanıma hassasiyeti ana ekrandaki **Eşik (uzaklık)** kutusundan ayarlanır (varsayılan `80`, `Classifier_Train.cs` içindeki `Threshold`).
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
| `Form1.cs` | Arayüz, kamera ve butonlar |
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

## Bilinen eksikler

- Canlılık kontrolü yok: telefondaki fotoğrafla tanınmak mümkün (doğruluk testinde ölçülüyor).
- Kamera bilgisayarında rıza geri alma ya da ad düzeltme ekranı yok (sunucuda `PUT /api/ogrenciler/{no}` hazır).
- Sunucuda aynı numara başka bir adla kayıtlıysa öğrenci sunucuya kaydedilemez (`OGRENCI_NO_KULLANIMDA`); Gönderimler listesinde `✗` ile görünür, elle düzeltilmeli.
