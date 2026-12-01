using ClosedXML.Excel;
using Yoklama.Ortak;

namespace Yoklama.Api.Servisler;

/// <summary>
/// Ders raporunu .xlsx olarak üretir. Tarih/saatler Europe/Istanbul'a çevrilir ve gerçek tarih hücresi olarak yazılır
/// (Excel'de sıralanabilir, biçimlendirilebilir). Sayılar RaporVerisi'nden gelir; API ile Excel hep aynıdır.
/// Sayfalar: Özet, Yoklama (öğrenci × oturum), Kayıtlar (her yoklama kaydı ayrıntısıyla), Oturumlar.
/// </summary>
public sealed class ExcelServisi(TimeProvider saat)
{
    public const string IcerikTuru = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string TarihSaat = "dd.MM.yyyy HH:mm";
    private const string TarihSaatSaniye = "dd.MM.yyyy HH:mm:ss";

    /// <summary>Dosya adı: {DersKodu}_yoklama_{yyyy-MM-dd}.xlsx (tarih Türkiye saatine göre bugün).</summary>
    public string DosyaAdi(RaporVerisi veri)
    {
        var kod = string.Concat(veri.Ders.Kod.Select(c => Path.GetInvalidFileNameChars().Contains(c) || char.IsWhiteSpace(c) ? '-' : c));
        return $"{kod}_yoklama_{TurkiyeSaati.Cevir(saat.GetUtcNow().UtcDateTime):yyyy-MM-dd}.xlsx";
    }

    public byte[] Olustur(RaporVerisi veri)
    {
        using var kitap = new XLWorkbook();
        OzetSayfasi(kitap.AddWorksheet("Özet"), veri);
        YoklamaSayfasi(kitap.AddWorksheet("Yoklama"), veri);
        KayitlarSayfasi(kitap.AddWorksheet("Kayıtlar"), veri);
        OturumlarSayfasi(kitap.AddWorksheet("Oturumlar"), veri);

        using var akis = new MemoryStream();
        kitap.SaveAs(akis);
        return akis.ToArray();
    }

    private void OzetSayfasi(IXLWorksheet s, RaporVerisi veri)
    {
        var ozet = veri.Ozet();
        s.Cell(1, 1).Value = $"{veri.Ders.Kod} - {veri.Ders.Ad}";
        s.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        s.Cell(2, 1).Value = "Rapor tarihi";
        TarihYaz(s.Cell(2, 2), saat.GetUtcNow().UtcDateTime, TarihSaat);
        s.Cell(3, 1).Value = "Kapalı oturum sayısı";
        s.Cell(3, 2).Value = ozet.ToplamOturumSayisi;
        s.Cell(4, 1).Value = "Saatler Türkiye saatidir. Yalnızca kapalı oturumlar ve derse kayıtlı öğrenciler sayılır.";
        s.Cell(4, 1).Style.Font.SetItalic();

        Baslik(s, 6, "Öğrenci No", "Ad Soyad", "Katıldığı", "Devamsız", "Katılım (%)");
        var satir = 7;
        foreach (var o in ozet.Ogrenciler)
        {
            s.Cell(satir, 1).SetValue(o.OgrenciNo); // metin: baştaki sıfırlar ve 10 hane korunur
            s.Cell(satir, 2).Value = o.AdSoyad;
            s.Cell(satir, 3).Value = o.KatildigiOturumSayisi;
            s.Cell(satir, 4).Value = o.DevamsizlikSayisi;
            s.Cell(satir, 5).Value = o.KatilimYuzdesi;
            s.Cell(satir, 5).Style.NumberFormat.Format = "0.0";
            satir++;
        }
        Genislikler(s, 14, 28, 11, 11, 12);
        IcerigeGoreGenislet(s, 1, 4); // 1: ders başlığı, 4: açıklama; sağları boş, yana taşarlar
        s.SheetView.FreezeRows(6);
    }

    private static void YoklamaSayfasi(IXLWorksheet s, RaporVerisi veri)
    {
        Baslik(s, 1, "Öğrenci No", "Ad Soyad");
        for (var i = 0; i < veri.Oturumlar.Count; i++)
        {
            var hucre = s.Cell(1, 3 + i);
            TarihYaz(hucre, veri.Oturumlar[i].Baslangic, TarihSaat);
            hucre.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.LightGray);
            s.Column(3 + i).Width = 17;
        }

        var satir = 2;
        foreach (var o in veri.Ogrenciler)
        {
            s.Cell(satir, 1).SetValue(o.OgrenciNo);
            s.Cell(satir, 2).Value = o.AdSoyad;
            for (var i = 0; i < veri.Oturumlar.Count; i++)
            {
                var k = veri.Kayit(veri.Oturumlar[i].Id, o.Id);
                var hucre = s.Cell(satir, 3 + i);
                hucre.Value = k is { Geldi: true } ? (k.Kaynak == YoklamaKaynagi.Elle ? "Geldi (elle)" : "Geldi") : "Gelmedi";
                if (k is not { Geldi: true }) hucre.Style.Font.SetFontColor(XLColor.DarkRed);
            }
            satir++;
        }
        Genislikler(s, 14, 28);
        IcerigeGoreGenislet(s);
        s.SheetView.Freeze(1, 2);
    }

    private static void KayitlarSayfasi(IXLWorksheet s, RaporVerisi veri)
    {
        Baslik(s, 1, "Oturum Başlangıcı", "Öğrenci No", "Ad Soyad", "Durum", "Zaman", "Kaynak", "Mesafe", "Düzelten Öğretmen", "Düzeltme Zamanı");
        var oturumlar = veri.Oturumlar.ToDictionary(o => o.Id);
        var ogrenciler = veri.Ogrenciler.ToDictionary(o => o.Id);
        var satir = 2;
        foreach (var k in veri.Kayitlar.OrderBy(k => oturumlar[k.OturumId].Baslangic).ThenBy(k => ogrenciler[k.OgrenciId].OgrenciNo))
        {
            TarihYaz(s.Cell(satir, 1), oturumlar[k.OturumId].Baslangic, TarihSaat);
            s.Cell(satir, 2).SetValue(ogrenciler[k.OgrenciId].OgrenciNo);
            s.Cell(satir, 3).Value = ogrenciler[k.OgrenciId].AdSoyad;
            s.Cell(satir, 4).Value = k.Geldi ? "Geldi" : "Gelmedi (düzeltildi)";
            TarihYaz(s.Cell(satir, 5), k.Zaman, TarihSaatSaniye);
            s.Cell(satir, 6).Value = k.Kaynak == YoklamaKaynagi.Elle ? "elle" : "kamera";
            if (k.Mesafe is double m) s.Cell(satir, 7).Value = m;
            if (k.DuzeltenOgretmen is not null) s.Cell(satir, 8).Value = k.DuzeltenOgretmen.AdSoyad;
            if (k.DuzeltmeZamani is DateTime dz) TarihYaz(s.Cell(satir, 9), dz, TarihSaatSaniye);
            satir++;
        }
        Genislikler(s, 18, 14, 28, 20, 20, 9, 9, 22, 20);
        IcerigeGoreGenislet(s);
        s.SheetView.FreezeRows(1);
    }

    private static void OturumlarSayfasi(IXLWorksheet s, RaporVerisi veri)
    {
        var ozet = veri.Ozet();
        Baslik(s, 1, "Oturum No", "Başlangıç", "Bitiş", "Gelen", "Toplam Öğrenci");
        var satir = 2;
        foreach (var o in veri.Oturumlar)
        {
            s.Cell(satir, 1).Value = o.Id;
            TarihYaz(s.Cell(satir, 2), o.Baslangic, TarihSaat);
            if (o.Bitis is DateTime b) TarihYaz(s.Cell(satir, 3), b, TarihSaat);
            s.Cell(satir, 4).Value = veri.Kayitlar.Count(k => k.OturumId == o.Id && k.Geldi);
            s.Cell(satir, 5).Value = ozet.Ogrenciler.Count;
            satir++;
        }
        Genislikler(s, 11, 18, 18, 9, 15);
        IcerigeGoreGenislet(s);
        s.SheetView.FreezeRows(1);
    }

    /// <summary>UTC değeri Türkiye saatine çevirip gerçek tarih hücresi olarak yazar.</summary>
    private static void TarihYaz(IXLCell hucre, DateTime utc, string bicim)
    {
        hucre.Value = DateTime.SpecifyKind(TurkiyeSaati.Cevir(utc), DateTimeKind.Unspecified);
        hucre.Style.DateFormat.Format = bicim;
    }

    private static void Baslik(IXLWorksheet s, int satir, params string[] basliklar)
    {
        for (var i = 0; i < basliklar.Length; i++)
        {
            s.Cell(satir, i + 1).Value = basliklar[i];
            s.Cell(satir, i + 1).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.LightGray);
        }
    }

    // Sütunların en az genişlikleri. İçerik daha uzunsa IcerigeGoreGenislet genişletir.
    private static void Genislikler(IXLWorksheet s, params double[] genislikler)
    {
        for (var i = 0; i < genislikler.Length; i++) s.Column(i + 1).Width = genislikler[i];
    }

    private const double EnCokGenislik = 60;

    /// <summary>
    /// Her sütunu en uzun hücre metni sığacak kadar genişletir; hiç daraltmaz, en çok <see cref="EnCokGenislik"/>.
    /// AdjustToContents kullanılmaz: yazı tipi ölçümü ister, sunucuda yazı tipi olmayabilir. Genişlik, görünen
    /// metnin karakter sayısından tahmin edilir (Excel'in genişlik birimi bir rakamın genişliğidir; harflerin çoğu
    /// daha dardır, tahmin biraz geniş kalır). Kalın ve büyük yazı için pay eklenir.
    /// Ölçülmeyenler: <paramref name="haricSatirlar"/> (sağı boş olduğu için yana taşan başlık/açıklama satırları)
    /// ve birleştirilmiş hücreler (birden fazla sütuna yayıldıkları için tek sütunu genişletmemeli).
    /// </summary>
    private static void IcerigeGoreGenislet(IXLWorksheet s, params int[] haricSatirlar)
    {
        foreach (var sutun in s.ColumnsUsed())
        {
            var gereken = sutun.CellsUsed()
                .Where(h => !haricSatirlar.Contains(h.Address.RowNumber) && !h.IsMerged())
                .Select(h => h.GetFormattedString().Length * (h.Style.Font.Bold ? 1.1 : 1.0) * h.Style.Font.FontSize / 11 + 2)
                .DefaultIfEmpty(0)
                .Max();
            sutun.Width = Math.Max(sutun.Width, Math.Min(gereken, EnCokGenislik));
        }
    }
}
