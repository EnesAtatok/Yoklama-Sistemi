using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Yoklama.Api.Dto;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Api.Veri;

namespace Yoklama.Api.Tests;

/// <summary>
/// Rapor sayıları K4'ün ornek-veri.json dosyasıyla doğrulanır. Beklenen değerler API'nin kodundan bağımsız olarak,
/// testte doğrudan JSON'dan hesaplanır; ayrıca docs/test-verisi/README.md'de yazan bilinen değerlerle karşılaştırılır.
/// </summary>
public sealed class OrnekVeriRaporTestleri
{
    private const string Sifre = "Ornek-Sifre-1";

    private sealed class OrnekVeriUygulamasi : TestUygulamasi
    {
        protected override bool TestVerisiYukle => false;
    }

    private static string OrnekVeriYolu()
    {
        var klasor = new DirectoryInfo(AppContext.BaseDirectory);
        while (klasor is not null && !File.Exists(Path.Combine(klasor.FullName, "docs", "test-verisi", "ornek-veri.json")))
            klasor = klasor.Parent;
        Assert.NotNull(klasor);
        return Path.Combine(klasor!.FullName, "docs", "test-verisi", "ornek-veri.json");
    }

    private static async Task<OrnekVeriUygulamasi> TohumlaAsync()
    {
        var u = new OrnekVeriUygulamasi();
        _ = u.Server; // uygulamayı başlat (migration'lar uygulanır)
        using var kapsam = u.Services.CreateScope();
        var yuklendi = await OrnekVeriTohumu.YukleAsync(
            kapsam.ServiceProvider.GetRequiredService<YoklamaDbContext>(), OrnekVeriYolu(), Sifre,
            kapsam.ServiceProvider.GetRequiredService<IPasswordHasher<Ogretmen>>(), NullLogger.Instance);
        Assert.True(yuklendi);
        return u;
    }

    /// <summary>JSON'dan bağımsız hesap: ders → (kapalı oturum sayısı, öğrenci no → katıldığı oturum sayısı).</summary>
    private static Dictionary<string, (int Toplam, Dictionary<string, int> Katilim)> BeklenenHesapla()
    {
        using var belge = JsonDocument.Parse(File.ReadAllText(OrnekVeriYolu()));
        var k = belge.RootElement;
        var dersKodu = k.GetProperty("Ders").EnumerateArray().ToDictionary(d => d.GetProperty("Id").GetInt32(), d => d.GetProperty("Kod").GetString()!);
        var ogrenciNo = k.GetProperty("Ogrenci").EnumerateArray().ToDictionary(o => o.GetProperty("Id").GetInt32(), o => o.GetProperty("OgrenciNo").GetString()!);
        var kapali = k.GetProperty("Oturum").EnumerateArray()
            .Where(o => o.GetProperty("Durum").GetString() == "kapali")
            .ToDictionary(o => o.GetProperty("Id").GetInt32(), o => o.GetProperty("DersId").GetInt32());

        var sonuc = new Dictionary<string, (int, Dictionary<string, int>)>();
        foreach (var (dersId, kod) in dersKodu)
        {
            var oturumlar = kapali.Where(x => x.Value == dersId).Select(x => x.Key).ToHashSet();
            var ogrenciler = k.GetProperty("DersOgrenci").EnumerateArray()
                .Where(x => x.GetProperty("DersId").GetInt32() == dersId)
                .Select(x => x.GetProperty("OgrenciId").GetInt32());
            var katilim = ogrenciler.ToDictionary(
                id => ogrenciNo[id],
                id => k.GetProperty("Yoklama").EnumerateArray().Count(y =>
                    y.GetProperty("OgrenciId").GetInt32() == id && oturumlar.Contains(y.GetProperty("OturumId").GetInt32())));
            sonuc[kod] = (oturumlar.Count, katilim);
        }
        return sonuc;
    }

    private static async Task<DersRaporOzetiDto> RaporAsync(TestUygulamasi u, string eposta, int dersId)
    {
        var istemci = await u.OgretmenIstemcisiAsync(eposta, Sifre);
        return await (await istemci.GetAsync($"/api/raporlar/ders/{dersId}")).OkuAsync<DersRaporOzetiDto>();
    }

    [Fact]
    public async Task Rapor_her_ders_icin_ornek_veriden_bagimsiz_hesaplanan_sayilarla_ayni()
    {
        using var u = await TohumlaAsync();
        var beklenen = BeklenenHesapla();

        foreach (var (eposta, dersId) in new[] { ("selin.karaca@ornek.edu.tr", 1), ("selin.karaca@ornek.edu.tr", 2), ("kemal.turkmen@ornek.edu.tr", 3) })
        {
            var rapor = await RaporAsync(u, eposta, dersId);
            var (toplam, katilim) = beklenen[rapor.DersKod];

            Assert.Equal(toplam, rapor.ToplamOturumSayisi);
            Assert.Equal(katilim.Count, rapor.Ogrenciler.Count);
            foreach (var r in rapor.Ogrenciler)
            {
                Assert.Equal(katilim[r.OgrenciNo], r.KatildigiOturumSayisi);
                Assert.Equal(toplam - katilim[r.OgrenciNo], r.DevamsizlikSayisi);
            }
        }
    }

    [Fact]
    public async Task Rapor_test_verisi_READMEdeki_bilinen_degerlerle_ayni()
    {
        using var u = await TohumlaAsync();

        var blm301 = await RaporAsync(u, "selin.karaca@ornek.edu.tr", 1);
        var blm305 = await RaporAsync(u, "selin.karaca@ornek.edu.tr", 2);
        var blm311 = await RaporAsync(u, "kemal.turkmen@ornek.edu.tr", 3);

        Assert.Equal(("BLM301", 4, 18), (blm301.DersKod, blm301.ToplamOturumSayisi, blm301.Ogrenciler.Count));
        // Mustafa Çelik: BLM301'in 4 oturumunun yalnızca 1'ine gelmiş.
        var mustafa = blm301.Ogrenciler.Single(o => o.OgrenciNo == "1231600005");
        Assert.Equal((1, 3, 25.0), (mustafa.KatildigiOturumSayisi, mustafa.DevamsizlikSayisi, mustafa.KatilimYuzdesi));
        // Özge Erdoğan: BLM305 ve BLM311'de hiç kaydı yok.
        foreach (var rapor in new[] { blm305, blm311 })
        {
            var ozge = rapor.Ogrenciler.Single(o => o.OgrenciNo == "1231600022");
            Assert.Equal((0, 4, 0.0), (ozge.KatildigiOturumSayisi, ozge.DevamsizlikSayisi, ozge.KatilimYuzdesi));
        }
    }

    [Fact]
    public async Task Gelmedi_olarak_duzeltilen_kayit_devamsiz_sayilir()
    {
        using var u = await TohumlaAsync();
        var selin = await u.OgretmenIstemcisiAsync("selin.karaca@ornek.edu.tr", Sifre);
        var once = await RaporAsync(u, "selin.karaca@ornek.edu.tr", 1);
        var hedef = once.Ogrenciler.First(o => o.KatildigiOturumSayisi > 0 && o.OgrenciNo != "1231600005");
        // Öğrencinin geldiği BLM301 oturumlarından biri (oturum 1-4 BLM301'e ait).
        var oturumId = await u.DbIleAsync(db => Task.FromResult(db.Yoklamalar
            .Where(y => y.OgrenciId == hedef.OgrenciId && y.Oturum.DersId == 1 && y.Geldi)
            .Select(y => y.OturumId).First()));

        await selin.ElleDuzeltAsync(oturumId, hedef.OgrenciId, geldi: false);
        var sonra = (await RaporAsync(u, "selin.karaca@ornek.edu.tr", 1)).Ogrenciler.Single(o => o.OgrenciId == hedef.OgrenciId);

        Assert.Equal(hedef.KatildigiOturumSayisi - 1, sonra.KatildigiOturumSayisi);
        Assert.Equal(hedef.DevamsizlikSayisi + 1, sonra.DevamsizlikSayisi);
        Assert.Equal(1, await u.DbIleAsync(db => Task.FromResult(
            db.Yoklamalar.Count(y => y.OgrenciId == hedef.OgrenciId && y.OturumId == oturumId)))); // kayıt silinmedi
    }
}
