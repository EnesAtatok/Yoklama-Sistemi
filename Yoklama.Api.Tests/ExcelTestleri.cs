using System.Net;
using System.Text.Json;
using ClosedXML.Excel;
using Yoklama.Api.Servisler;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Api.Veri;

namespace Yoklama.Api.Tests;

/// <summary>GET /api/raporlar/ders/{id}/excel.</summary>
public sealed class ExcelTestleri
{
    private const int TurkceDersId = 50;
    private const string TurkceKod = "TÜRK101";
    private const string TurkceAd = "Türkçe Dil Bilgisi ve Yazım Kuralları";

    private static async Task<(TestUygulamasi U, HttpClient Ayse, DateTime OturumBaslangic, DateTime YoklamaZamani)> HazirlaAsync()
    {
        var u = new TestUygulamasi();
        await u.DbIleAsync(async db =>
        {
            db.Dersler.Add(new Ders { Id = TurkceDersId, Kod = TurkceKod, Ad = TurkceAd, OgretmenId = TestVerisi.AyseId });
            db.DersOgrencileri.Add(new DersOgrenci { DersId = TurkceDersId, OgrenciId = TestVerisi.RizaliOgrenciId });
            return await db.SaveChangesAsync();
        });
        // Saniyesiz, UTC 06:30 → Türkiye 09:30.
        var baslangic = new DateTime(2026, 11, 2, 6, 30, 0, DateTimeKind.Utc);
        var oturumId = await u.KapaliOturumEkleAsync(TurkceDersId, baslangic, baslangic.AddHours(2));
        var zaman = baslangic.AddMinutes(4).AddSeconds(15);
        var yanit = await u.CihazIstemcisi().YoklamaGonderAsync(oturumId, TestVerisi.RizaliOgrenciNo, new DateTimeOffset(zaman));
        Assert.Equal(HttpStatusCode.Created, yanit.StatusCode);
        return (u, await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta), baslangic, zaman);
    }

    [Fact]
    public async Task Dosya_adi_ders_kodu_ve_tarih_icerir_Turkce_karakter_basligi_bozmaz()
    {
        var (u, ayse, _, _) = await HazirlaAsync();
        using var _u = u;
        var bugun = TurkiyeSaati.Cevir(DateTime.UtcNow).ToString("yyyy-MM-dd");

        var yanit = await ayse.GetAsync($"/api/raporlar/ders/{TurkceDersId}/excel");

        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        Assert.Equal(ExcelServisi.IcerikTuru, yanit.Content.Headers.ContentType?.MediaType);
        var cd = yanit.Content.Headers.ContentDisposition!;
        Assert.Equal("attachment", cd.DispositionType);
        Assert.Equal($"{TurkceKod}_yoklama_{bugun}.xlsx", cd.FileNameStar);          // UTF-8, tam ad
        Assert.All(cd.FileName!.Trim('"'), c => Assert.True(c < 128, $"filename ASCII değil: {cd.FileName}"));
        Assert.EndsWith($"_yoklama_{bugun}.xlsx", cd.FileName!.Trim('"'));
        var hamBaslik = string.Join("", yanit.Content.Headers.GetValues("Content-Disposition"));
        Assert.All(hamBaslik, c => Assert.True(c < 128, $"Başlıkta ASCII dışı karakter: {hamBaslik}"));
    }

    [Fact]
    public async Task Tarih_ve_saatler_Istanbul_saatinde_gercek_tarih_hucresi_API_ise_UTC()
    {
        var (u, ayse, baslangic, zaman) = await HazirlaAsync();
        using var _u = u;

        var bytes = await (await ayse.GetAsync($"/api/raporlar/ders/{TurkceDersId}/excel")).Content.ReadAsByteArrayAsync();
        using var kitap = new XLWorkbook(new MemoryStream(bytes));

        // Özet: başlıkta Türkçe ders adı bozulmadan
        Assert.Equal($"{TurkceKod} - {TurkceAd}", kitap.Worksheet("Özet").Cell(1, 1).GetString());

        // Yoklama sayfası: oturum başlığı tarih hücresi, 06:30Z → 09:30 (İstanbul)
        var baslik = kitap.Worksheet("Yoklama").Cell(1, 3);
        Assert.Equal(XLDataType.DateTime, baslik.DataType);
        Assert.Equal(new DateTime(2026, 11, 2, 9, 30, 0), baslik.GetDateTime());
        Assert.Equal("Geldi", kitap.Worksheet("Yoklama").Cell(2, 3).GetString());

        // Kayıtlar sayfası: yoklama zamanı saniyesiyle, tarih hücresi
        var zamanHucresi = kitap.Worksheet("Kayıtlar").Cell(2, 5);
        Assert.Equal(XLDataType.DateTime, zamanHucresi.DataType);
        Assert.Equal(new DateTime(2026, 11, 2, 9, 34, 15), zamanHucresi.GetDateTime());
        Assert.Equal(TestVerisi.RizaliOgrenciNo, kitap.Worksheet("Kayıtlar").Cell(2, 2).GetString());
        Assert.Equal(XLDataType.Text, kitap.Worksheet("Kayıtlar").Cell(2, 2).DataType); // numara metin

        // Oturumlar sayfası: başlangıç ve bitiş tarih hücresi
        var oturumlar = kitap.Worksheet("Oturumlar");
        Assert.Equal(new DateTime(2026, 11, 2, 9, 30, 0), oturumlar.Cell(2, 2).GetDateTime());
        Assert.Equal(new DateTime(2026, 11, 2, 11, 30, 0), oturumlar.Cell(2, 3).GetDateTime());

        // API aynı anı UTC olarak döndürür
        var json = await ayse.GetStringAsync($"/api/oturumlar?dersId={TurkceDersId}");
        using var belge = JsonDocument.Parse(json);
        Assert.Equal("2026-11-02T06:30:00Z", belge.RootElement[0].GetProperty("baslangic").GetString());
        var kayit = await ayse.GetStringAsync($"/api/oturumlar/{belge.RootElement[0].GetProperty("id").GetInt32()}/yoklama");
        using var kayitBelgesi = JsonDocument.Parse(kayit);
        Assert.Equal(zaman.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            kayitBelgesi.RootElement.GetProperty("ogrenciler")[0].GetProperty("zaman").GetString());
        Assert.Equal(baslangic, zaman.AddMinutes(-4).AddSeconds(-15));
    }

    [Fact]
    public async Task Excel_ozet_sayilari_rapor_ucuyla_ayni()
    {
        var (u, ayse, _, _) = await HazirlaAsync();
        using var _u = u;

        var rapor = await (await ayse.GetAsync($"/api/raporlar/ders/{TurkceDersId}")).OkuAsync<Dto.DersRaporOzetiDto>();
        var bytes = await (await ayse.GetAsync($"/api/raporlar/ders/{TurkceDersId}/excel")).Content.ReadAsByteArrayAsync();
        using var kitap = new XLWorkbook(new MemoryStream(bytes));
        var ozet = kitap.Worksheet("Özet");

        Assert.Equal(rapor.ToplamOturumSayisi, ozet.Cell(3, 2).GetValue<int>());
        var r = Assert.Single(rapor.Ogrenciler);
        Assert.Equal(r.OgrenciNo, ozet.Cell(7, 1).GetString());
        Assert.Equal(r.KatildigiOturumSayisi, ozet.Cell(7, 3).GetValue<int>());
        Assert.Equal(r.DevamsizlikSayisi, ozet.Cell(7, 4).GetValue<int>());
        Assert.Equal(r.KatilimYuzdesi, ozet.Cell(7, 5).GetValue<double>());
    }
}
