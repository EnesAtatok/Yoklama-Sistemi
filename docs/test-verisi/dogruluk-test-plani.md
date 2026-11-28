# Tanıma doğruluğu test planı

## Amaç

Uygulama kayıtlı bir öğrenciyi farklı koşullarda ne sıklıkla doğru tanıyor, kayıtsız birini ya da başka birini
ne sıklıkla kabul ediyor ve hangi eşik değeri bu ikisini en iyi dengeliyor?

## Ön koşullar

- Kayıt ekranı (öğrenci başına 15 yüz karesi) ve tanıma aynı bilgisayarda, aynı kamerayla çalışıyor.
- **Test modu (K1'den istenecek):** Uygulama şu an "Bilinmiyor" durumunda ekranda ne uzaklığı ne de en yakın
  kişiyi gösteriyor. Eşik analizinde 80'in üstü (90–120) hesaplanabilsin diye, test sırasında ekranda her zaman
  en yakın öğrenci no ve uzaklık görünmeli, ör. `Bilinmiyor (9000000004, 93)`. Bu yapılamazsa eşik analizi
  50–80 ile sınırlı kalır; raporda bu belirtilir.
- Sonuçlar `dogruluk-sonuclari-sablonu.csv` dosyasının bir kopyasına (`dogruluk-sonuclari.csv`) yazılır.

## Katılımcılar

| Grup | Sayı | Katılımcı kodu | Ne yapar |
|---|---|---|---|
| Kayıtlı | en az 10, hedef 15–20 (ekip dahil) | K01–K20 | Uygulamanın kayıt ekranıyla kaydolur, 10 deneme |
| Kayıtsız | en az 5 | K21–K30 | Hiç kaydolmaz, 4 deneme (yanlış kabul testi) |

- Kayıt ekranına gerçek bilgi girilmez. Öğrenci No yerine test numarası girilir (K01 → `9000000001`,
  K02 → `9000000002` …), Ad Soyad yerine `Test K01` yazılır. Ekranda görünen ve CSV'ye yazılan numara budur.
- Herkese başlamadan önce `gonullu-riza-formu.md` imzalatılır. Ad soyad ile katılımcı kodu arasındaki eşleşme
  yalnızca bu kağıt formlarda bulunur; formlar taranıp repoya konmaz.
- Yüz verisi repoya girmez (`TrainedFaces/` zaten `.gitignore`'da). Test bitince test bilgisayarındaki
  `TrainedFaces/` klasörü, içindeki kayıt dosyasıyla birlikte silinir.

## Koşullar

Test, kayıttan **en az 1 gün sonra**, aynı bilgisayar, aynı kamera ve aynı yerde yapılır.

Kayıtlı kişi başına 10 deneme:

| Kosul (CSV) | Deneme | Nasıl |
|---|---|---|
| `normal` | 4 | Odanın normal ışığı, kameraya düz bakış |
| `los` | 2 | Tavan ışığı kapalı ya da perdeler çekili; yüz seçilebiliyor ama karanlık |
| `aksesuar` | 2 | Gözlüklüyse gözlüksüz, gözlüksüzse şapkalı |
| `profil` | 2 | Baş yaklaşık 45° yana dönük (yarı profil) |

Kayıtsız kişi başına 4 deneme, hepsi `normal`.

Toplam deneme = kayıtlı kişi × 10 + kayıtsız kişi × 4 + 10 fotoğraf denemesi
(ör. 15 + 5 kişiyle 150 + 20 + 10 = 180).

## Bir deneme

1. Kadrajda yalnızca deneyen kişi bulunur. Kişi kadraja girer ve kameraya 3 saniye bakar.
2. Uygulayıcı 3. saniyenin sonunda ekranda görüneni not eder: öğrenci no ve parantez içindeki uzaklık.
   Ekranda "Bilinmiyor" yazıyorsa o not edilir (test modunda yanındaki no ve uzaklıkla birlikte).
3. Yüz çerçevesi hiç çıkmadıysa sonuç "tespit yok"tur.
4. Kişi kadrajdan çıkar; sonraki deneme yeniden girişle başlar.

CSV'ye hemen işlenir:

| Sonuc | Ne zaman |
|---|---|
| `dogru` | Kişi kendi numarasıyla tanındı (foto grubunda: fotoğraftaki kişinin numarasıyla) |
| `yanlis-kisi` | Başka bir numara göründü (kayıtsız grupta: herhangi bir numara göründü) |
| `bilinmiyor` | "Bilinmiyor" göründü |
| `tespit-yok` | Yüz bulunamadı |

- `Sonuc`, uygulamanın test sırasındaki eşiğine (80) göre ekranda görünen sonuçtur. Diğer eşikler sonradan hesaplanır.
- `TaninanOgrenciNo`: ekrandaki numara (test modunda "Bilinmiyor"da en yakın numara). `Uzaklik`: ekrandaki tam sayı.
  İkisi de `tespit-yok`ta boş kalır. `GercekOgrenciNo` kayıtsız grupta boştur.

## Ölçülecekler

"Kayıtlı deneme", kayıtlı gruptaki bütün denemelerdir (`tespit-yok` dahil). "Kayıtsız deneme" de aynı şekilde sayılır.

- **Doğru tanıma oranı** = kayıtlı gruptaki `dogru` / kayıtlı deneme
- **Yanlış red oranı (FRR)** = kayıtlı gruptaki `bilinmiyor` / kayıtlı deneme
- **Yanlış kabul oranı (FAR)**, iki durum ayrı ayrı ve toplam olarak:
  - Başkası sanılma = kayıtlı gruptaki `yanlis-kisi` / kayıtlı deneme
  - Kayıtsız kabul = kayıtsız gruptaki `yanlis-kisi` / kayıtsız deneme
  - Toplam = (iki `yanlis-kisi` sayısının toplamı) / (kayıtlı deneme + kayıtsız deneme)
- **Tespit edilemeyen deneme oranı** = `tespit-yok` / (kayıtlı deneme + kayıtsız deneme)

Kontrol: kayıtlı grupta `dogru + yanlis-kisi + bilinmiyor + tespit-yok` = kayıtlı deneme.
Oranlar hem yüzde hem sayı olarak verilir, ör. %91,3 (137/150). Fotoğraf denemeleri bu oranlara katılmaz.

## Eşik analizi

- Uzaklıklar ham olarak kaydedildiği için 50, 60, 70, 80, 90, 100, 110, 120 eşiklerinin her biri için
  bütün denemeler yeniden sınıflanır: `Uzaklik ≤ eşik` ise `TaninanOgrenciNo` ile tanınmış, değilse `bilinmiyor`
  sayılır (eşitlik uygulamadaki gibi tanınmış sayılır). `tespit-yok` eşikten etkilenmez.
- Her eşik için doğru tanıma, FAR ve FRR hesaplanır. Sonuç eşik tablosu ve bir çizgi grafik olarak rapora girer
  (x: eşik; çizgiler: doğru tanıma, FAR toplam, FRR).
- Seçilen eşik bu grafikle gerekçelendirilir. Öneri: Yoklamada yanlış kabul (başkasının yerine yoklama alınması),
  yanlış redden daha zararlıdır, çünkü yanlış red öğretmenin elle girişiyle düzeltilebilir. Bu yüzden FAR'ın
  0'a en yakın kaldığı eşikler arasından doğru tanıması en yüksek olan seçilir.

## Fotoğraf saldırısı (bilinen sınırlamanın ölçümü)

- Kayıtlı gruptan, rıza formunda bu testi ayrıca kabul eden 5 kişinin önden çekilmiş fotoğrafı telefon ekranında
  kameraya 2'şer kez gösterilir: 10 deneme, `Grup` = `foto`, `Kosul` = `telefon`.
- Deneme yukarıdaki gibi yapılır. `dogru`, fotoğrafın yoklama alınacak kadar tanındığı (saldırının başarılı olduğu) anlamına gelir.
- Raporda "10 denemenin X'inde fotoğrafla yoklama alındı" diye verilir. Uygulamada canlılık kontrolü olmadığı
  bilinen sınırlama olarak yazılır.
- Fotoğraflar test biter bitmez telefondan silinir.

## Model karşılaştırması (SFace'e geçilirse)

- K1 modeli YuNet + SFace'e yükseltirse aynı denemeler aynı kişilerle, aynı koşullarda ve aynı sayıda tekrarlanır.
  Sonuçlar ayrı bir dosyaya (`dogruluk-sonuclari-sface.csv`) yazılır.
- **Yön terstir:** SFace'in verdiği değer uzaklık değil **kosinüs benzerliğidir** (0–1, büyük = daha benzer).
  `Uzaklik` sütununa bu benzerlik yazılır (Türkçe Excel için ondalık virgülle, ör. `0,52`). Tanınma kuralı
  `değer ≥ eşik` olur. Eşik aralığı da farklıdır, ör. 0,20–0,60 arası 0,05 adımla
  (OpenCV örneklerinde önerilen eşik 0,363).
- YuNet, Haar Cascade'in yerini aldığı için tespit edilemeyen deneme oranı da karşılaştırılır.
- Sonuçlar yan yana tablolanır: her ölçü için LBPH (seçilen eşik) ve SFace (seçilen eşik) sütunları.

## Raporda verilecek tablolar

**1. Özet tablo** ("kaç kişi, kaç deneme, kaç hata" sorusunun cevabı)

| Ölçü | LBPH (eşik …) | SFace (eşik …) |
|---|---|---|
| Kayıtlı kişi / deneme | | |
| Kayıtsız kişi / deneme | | |
| Doğru tanıma | | |
| Yanlış red (FRR) | | |
| Yanlış kabul: başkası sanılma | | |
| Yanlış kabul: kayıtsız kabul | | |
| Yanlış kabul: toplam | | |
| Tespit yok | | |
| Fotoğrafla yoklama alınan | …/10 | …/10 |

**2. Koşul bazında doğru tanıma** (kayıtlı grup)

| Koşul | Deneme | dogru | bilinmiyor | yanlis-kisi | tespit-yok | Doğru tanıma |
|---|---|---|---|---|---|---|
| normal | | | | | | |
| los | | | | | | |
| aksesuar | | | | | | |
| profil | | | | | | |
| **Toplam** | | | | | | |

**3. Eşik tablosu** (LBPH; SFace için aynı tablo benzerlik eşikleriyle)

| Eşik | Doğru tanıma | FRR | FAR: başkası | FAR: kayıtsız | FAR: toplam |
|---|---|---|---|---|---|
| 50 | | | | | |
| 60 | | | | | |
| 70 | | | | | |
| 80 | | | | | |
| 90 | | | | | |
| 100 | | | | | |
| 110 | | | | | |
| 120 | | | | | |
