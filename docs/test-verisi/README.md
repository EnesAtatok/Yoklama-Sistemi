# Örnek test verisi

`ornek-veri.json`, yoklama sistemini geliştirirken ve test ederken kullanılacak **sahte** veridir.
İçindeki adlar, numaralar ve e-posta adresleri uydurmadır; gerçek kişi içermez.
E-postalar `@ornek.edu.tr` alan adını kullanır, `SifreHash` alanında gerçek hash yerine `ORNEK-HASH` yazar.

## Şema

Veri, ekibin **taslak** veritabanı şemasına göre hazırlandı. Alan adları taslaktakiyle aynıdır.
Şema kesinleşince alan adları bu dosyada da güncellenecek.

Dosya tek bir JSON nesnesidir. Her tablo bir dizidir:
`Ogretmen`, `Ders`, `Ogrenci`, `DersOgrenci`, `Oturum`, `Yoklama`.
Tarihler ISO 8601 biçimindedir ve `+03:00` saat dilimini kullanır.

## Kim nasıl kullanır

- **K2 (veritabanı):** Veritabanını doldurmak (seed) için. Id'ler 1'den başlar ve yabancı anahtarlar
  gerçekten var olan kayıtları gösterir; tablolar yukarıdaki sırayla eklenebilir.
- **K3 (panel):** Sunucu hazır olmadan paneli bu dosyayla geliştirmek için.
  Bütün oturumlar `kapali` durumundadır; canlı oturumu panel kendisi açar.

## İçerik özeti

| Tablo | Kayıt |
|---|---|
| Ogretmen | 2 |
| Ders | 3 (BLM301, BLM305 → 1. öğretmen; BLM311 → 2. öğretmen) |
| Ogrenci | 30 (OgrenciNo 1231600001 – 1231600030) |
| DersOgrenci | 51 (BLM301: 18, BLM305: 17, BLM311: 16 öğrenci) |
| Oturum | 12 (her ders için Kasım 2026'da haftada bir, 4 kapalı oturum) |
| Yoklama | 165 (145 kamera, 20 elle) |

- Oturumlar: BLM301 pazartesi 09:00–10:50, BLM305 çarşamba 13:00–14:50, BLM311 perşembe 10:00–11:50.
- Genel katılım %80,9 (BLM301 %81,9, BLM305 %79,4, BLM311 %81,2).
- Yoklama zamanları oturum başladıktan sonraki ilk 15 dakika içindedir.
- Her oturumda 1-2 elle kayıt vardır. Kamera kayıtlarında `Mesafe` 35–75 arasıdır, elle kayıtlarda `null`.
- Yoklama kaydı olmayan öğrenci o oturumda devamsız sayılır.

## Alanlar

- **Mesafe:** Kamera kaydında tanıma modelinin verdiği değerdir. Şu anki model LBPH'dir: değer uzaklıktır,
  küçük olması daha emin demektir (eşik `Classifier_Train.cs`'te 80). Model SFace'e yükseltilirse
  değer kosinüs benzerliği olur (0-1, büyük = daha emin); o zaman bu alanın adı ve örnek değerleri
  güncellenmelidir. Elle girilen kayıtlarda `null`'dur.

## Özel durumlar

**Rıza vermeyen öğrenciler** (`RizaTarihi` = `null`). Bu öğrencilerin yoklama kayıtlarının hepsi elle girilmiştir:

- 1231600007 – Ali Yıldırım
- 1231600015 – Ömer Çetin
- 1231600028 – Gizem Acar

**Devamsızlığı yüksek öğrenciler.** Raporlarda görünmeleri için eklendiler. Diğer öğrencilerin hiçbir derste 2'den fazla devamsızlığı yoktur:

- 1231600005 – Mustafa Çelik: BLM301'in 4 oturumunun 3'ünde yok (yalnızca 9 Kasım oturumuna gelmiş).
  "Sınırı aşan ama ara sıra gelen öğrenci" durumunu test etmek için var.
- 1231600022 – Özge Erdoğan: BLM305'te 4/4, BLM311'de 4/4 yok; hiçbir yoklama kaydı yok.
  "Hiç kaydı olmayan öğrenci" durumunu test etmek için var.

## Doğruluk testi

- `dogruluk-test-plani.md`: Yüz tanıma doğruluğunun kaç kişiyle, hangi koşullarda ve hangi formüllerle ölçüleceğini anlatan protokoldür.
- `dogruluk-sonuclari-sablonu.csv`: Denemelerin tek tek işlendiği sonuç şablonudur (UTF-8 BOM'lu, `;` ayraçlı, Excel'de doğrudan açılır).
- `gonullu-riza-formu.md`: Teste katılan her gönüllüye yazdırılıp imzalatılacak açık rıza formudur.
