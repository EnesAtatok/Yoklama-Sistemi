using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

/// <summary>
/// Aynı anda gelen istekler. Sonuç, kontrol mü yoksa tekil indeks mi tarafından yakalandığından bağımsız olmalı:
/// tam bir başarı, geri kalanlar tanımlı yanıt; hiçbir istek 500 almaz.
/// </summary>
public sealed class EszamanlilikTestleri
{
    private const int IstekSayisi = 8;

    [Fact]
    public async Task Ayni_yoklama_eszamanli_gonderilince_biri_201_digerleri_200_ve_tek_kayit()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);
        var kamera = u.CihazIstemcisi();

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, IstekSayisi)
            .Select(i => Task.Run(() => kamera.YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, mesafe: 40 + i))));

        Assert.Equal(1, yanitlar.Count(y => y.StatusCode == HttpStatusCode.Created));
        Assert.Equal(IstekSayisi - 1, yanitlar.Count(y => y.StatusCode == HttpStatusCode.OK));
        var kayitlar = await Task.WhenAll(yanitlar.Select(y => y.OkuAsync<YoklamaKaydiDto>()));
        Assert.Single(kayitlar.Select(k => k.Id).Distinct());
        Assert.Single(kayitlar.Select(k => k.Mesafe).Distinct()); // hepsi aynı (ilk yazılan) kaydı görür
        Assert.Equal(1, await u.DbIleAsync(db => db.Yoklamalar.CountAsync()));
    }

    [Fact]
    public async Task Ayni_derse_eszamanli_oturum_baslatilinca_biri_basarili_digerleri_ACIK_OTURUM_VAR()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanitlar = await Task.WhenAll(Enumerable.Range(0, IstekSayisi)
            .Select(_ => Task.Run(() => ayse.PostAsJsonAsync("/api/oturumlar", new { dersId = TestVerisi.AyseDersId }))));

        Assert.Equal(1, yanitlar.Count(y => y.StatusCode == HttpStatusCode.Created));
        var retler = yanitlar.Where(y => y.StatusCode != HttpStatusCode.Created).ToList();
        Assert.Equal(IstekSayisi - 1, retler.Count);
        foreach (var r in retler)
        {
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            Assert.Equal("ACIK_OTURUM_VAR", (await ProblemYaniti.OkuAsync(r)).Kod);
        }
        Assert.Equal(1, await u.DbIleAsync(db => db.Oturumlar.CountAsync(o => o.Durum == OturumDurumu.Acik)));
    }

    [Fact]
    public async Task Tekil_indeks_yaristan_sonra_da_korur()
    {
        // Uygulama kontrolünü atlayıp doğrudan veritabanına ikinci açık oturum yazmayı dener:
        // yarışta "kontrol" iki istekte de geçse bile son sözü indeks söyler.
        using var u = new TestUygulamasi();
        await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);

        var hata = await Record.ExceptionAsync(() => u.DbIleAsync(async db =>
        {
            db.Oturumlar.Add(new Veri.Oturum { DersId = TestVerisi.AyseDersId, Baslangic = DateTime.UtcNow, Durum = OturumDurumu.Acik });
            return await db.SaveChangesAsync();
        }));

        var dbHata = Assert.IsType<DbUpdateException>(hata);
        Assert.True(Veri.TekilIhlal.Mi(dbHata));
    }
}
