using System.Net;
using Yoklama.Api.Tests.Altyapi;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests;

/// <summary>GET /api/oturumlar?dersId= (panel, geçmiş oturumlar).</summary>
public sealed class GecmisOturumTestleri
{
    private static async Task<(TestUygulamasi U, int[] AyseOturumlari, int BurakOturumu)> HazirlaAsync()
    {
        var u = new TestUygulamasi();
        var simdi = DateTime.UtcNow;
        var eski = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, simdi.AddDays(-14), simdi.AddDays(-14).AddHours(2));
        var orta = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, simdi.AddDays(-7), simdi.AddDays(-7).AddHours(2));
        var acik = (await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId)).Id;
        var burak = await u.KapaliOturumEkleAsync(TestVerisi.BurakDersId, simdi.AddDays(-1), simdi.AddDays(-1).AddHours(2));
        return (u, [acik, orta, eski], burak);
    }

    [Fact]
    public async Task DersId_verilmezse_yalnizca_kendi_derslerinin_oturumlari_en_yeni_basta_gelir()
    {
        var (u, ayseOturumlari, _) = await HazirlaAsync();
        using var _u = u;
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var liste = await (await ayse.GetAsync("/api/oturumlar")).OkuAsync<List<OturumDto>>();

        Assert.Equal(ayseOturumlari, liste.Select(o => o.Id));
        Assert.Equal(OturumDurumu.Acik, liste[0].Durum);
    }

    [Fact]
    public async Task DersId_ile_yalnizca_o_dersin_oturumlari_gelir()
    {
        var (u, _, burakOturumu) = await HazirlaAsync();
        using var _u = u;
        var burak = await u.OgretmenIstemcisiAsync(TestVerisi.BurakEposta);

        var liste = await (await burak.GetAsync($"/api/oturumlar?dersId={TestVerisi.BurakDersId}")).OkuAsync<List<OturumDto>>();

        Assert.Equal(burakOturumu, Assert.Single(liste).Id);
    }

    [Fact]
    public async Task Baskasinin_dersi_icin_404_doner()
    {
        var (u, _, _) = await HazirlaAsync();
        using var _u = u;
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        var yanit = await ayse.GetAsync($"/api/oturumlar?dersId={TestVerisi.BurakDersId}");
        var olmayan = await ayse.GetAsync("/api/oturumlar?dersId=999");

        Assert.Equal(HttpStatusCode.NotFound, yanit.StatusCode);
        Assert.Equal("DERS_BULUNAMADI", (await ProblemYaniti.OkuAsync(yanit)).Kod);
        Assert.Equal(HttpStatusCode.NotFound, olmayan.StatusCode);
    }

    [Fact]
    public async Task Kamera_oturum_listesini_alamaz()
    {
        using var u = new TestUygulamasi();

        var yanit = await u.CihazIstemcisi().GetAsync("/api/oturumlar");

        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
    }
}
