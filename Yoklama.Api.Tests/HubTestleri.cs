using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Yoklama.Api.Tests.Altyapi;

namespace Yoklama.Api.Tests;

/// <summary>Gerçek SignalR bağlantısıyla (TestServer üzerinde WebSocket) hub davranışı.</summary>
public sealed class HubTestleri
{
    [Fact]
    public async Task Abone_olunan_oturuma_kamera_kaydi_YoklamaAlindi_olayi_olarak_gelir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        await using var hub = await u.HubBaglantisiAsync(await u.TokenAlAsync(TestVerisi.AyseEposta));
        var gelen = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<JsonElement>("YoklamaAlindi", olay => gelen.TrySetResult(olay));
        await hub.InvokeAsync("OturumaAboneOl", oturum.Id);

        await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo, mesafe: 47.2);
        var olay = await gelen.BekleAsync();

        // Ham JSON'a bakılır: alan adları ve değerler panelin göreceği gibi.
        Assert.Equal(oturum.Id, olay.GetProperty("oturumId").GetInt32());
        Assert.Equal(TestVerisi.RizaliOgrenciId, olay.GetProperty("ogrenciId").GetInt32());
        Assert.Equal(TestVerisi.RizaliOgrenciNo, olay.GetProperty("ogrenciNo").GetString());
        Assert.Equal("Rızalı Öğrenci", olay.GetProperty("adSoyad").GetString());
        Assert.Equal("kamera", olay.GetProperty("kaynak").GetString());
        Assert.Equal(47.2, olay.GetProperty("mesafe").GetDouble());
        Assert.True(olay.GetProperty("geldi").GetBoolean());
        Assert.EndsWith("Z", olay.GetProperty("zaman").GetString());
    }

    [Fact]
    public async Task Elle_gelmedi_duzeltmesi_YoklamaGeriAlindi_olayi_olarak_gelir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);

        await using var hub = await u.HubBaglantisiAsync(await u.TokenAlAsync(TestVerisi.AyseEposta));
        var geriAlindi = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var alindi = 0;
        hub.On<JsonElement>("YoklamaGeriAlindi", olay => geriAlindi.TrySetResult(olay));
        hub.On<JsonElement>("YoklamaAlindi", _ => Interlocked.Increment(ref alindi));
        await hub.InvokeAsync("OturumaAboneOl", oturum.Id);

        await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizaliOgrenciId, geldi: false);
        var olay = await geriAlindi.BekleAsync();

        Assert.False(olay.GetProperty("geldi").GetBoolean());
        Assert.Equal("elle", olay.GetProperty("kaynak").GetString());
        Assert.Equal(TestVerisi.RizaliOgrenciId, olay.GetProperty("ogrenciId").GetInt32());
        Assert.Equal(0, alindi); // "gelmedi" düzeltmesi paneli yanlışlıkla "geldi" yapan olayı tetiklemez
    }

    [Fact]
    public async Task Elle_geldi_isaretlemesi_YoklamaAlindi_olayi_olarak_gelir()
    {
        using var u = new TestUygulamasi();
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);

        await using var hub = await u.HubBaglantisiAsync(await u.TokenAlAsync(TestVerisi.AyseEposta));
        var gelen = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<JsonElement>("YoklamaAlindi", olay => gelen.TrySetResult(olay));
        await hub.InvokeAsync("OturumaAboneOl", oturum.Id);

        await ayse.ElleDuzeltAsync(oturum.Id, TestVerisi.RizasizOgrenciId, geldi: true);
        var olay = await gelen.BekleAsync();

        Assert.True(olay.GetProperty("geldi").GetBoolean());
        Assert.Equal("elle", olay.GetProperty("kaynak").GetString());
        Assert.Equal(JsonValueKind.Null, olay.GetProperty("mesafe").ValueKind);
    }

    [Fact]
    public async Task Baska_ogretmenin_oturumuna_abone_olmak_HubException_verir()
    {
        using var u = new TestUygulamasi();
        var oturum = await (await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta)).OturumAcAsync(TestVerisi.AyseDersId);

        await using var hub = await u.HubBaglantisiAsync(await u.TokenAlAsync(TestVerisi.BurakEposta));
        var gelen = 0;
        hub.On<JsonElement>("YoklamaAlindi", _ => Interlocked.Increment(ref gelen));

        var hata = await Assert.ThrowsAsync<HubException>(() => hub.InvokeAsync("OturumaAboneOl", oturum.Id));
        Assert.Contains("Oturum bulunamadı", hata.Message);

        await u.CihazIstemcisi().YoklamaGonderAsync(oturum.Id, TestVerisi.RizaliOgrenciNo);
        await Task.Delay(300);
        Assert.Equal(0, gelen); // gruba girmediği için Ayşe'nin oturumunun olayını almaz
    }

    [Fact]
    public async Task Kapali_oturuma_abone_olmak_HubException_verir()
    {
        using var u = new TestUygulamasi();
        var oturumId = await u.KapaliOturumEkleAsync(TestVerisi.AyseDersId, DateTime.UtcNow.AddHours(-3), DateTime.UtcNow.AddHours(-2));

        await using var hub = await u.HubBaglantisiAsync(await u.TokenAlAsync(TestVerisi.AyseEposta));

        var hata = await Assert.ThrowsAsync<HubException>(() => hub.InvokeAsync("OturumaAboneOl", oturumId));
        Assert.Contains("kapalı", hata.Message);
    }

    [Fact]
    public async Task Tokensiz_hub_baglantisi_reddedilir()
    {
        using var u = new TestUygulamasi();

        var hata = await Record.ExceptionAsync(() => u.HubBaglantisiAsync(""));

        Assert.NotNull(hata);
        Assert.Contains("401", hata!.Message);
    }

    // ---------------------------------------------------------------- OturumListesiDegisti

    /// <summary>Ayşe'nin TST101 dersinde açık oturum ve o oturuma abone hub bağlantısı.</summary>
    private static async Task<(int OturumId, HubConnection Hub, TaskCompletionSource<JsonElement> Olay)> ListeDinleAsync(TestUygulamasi u)
    {
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var oturum = await ayse.OturumAcAsync(TestVerisi.AyseDersId);
        var hub = await u.HubBaglantisiAsync(await u.TokenAlAsync(TestVerisi.AyseEposta));
        var olay = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<JsonElement>("OturumListesiDegisti", o => olay.TrySetResult(o));
        await hub.InvokeAsync("OturumaAboneOl", oturum.Id);
        return (oturum.Id, hub, olay);
    }

    [Fact]
    public async Task Ogrenci_silinince_acik_oturuma_OturumListesiDegisti_ogrenci_silindi_gelir()
    {
        using var u = new TestUygulamasi();
        var (oturumId, hub, olay) = await ListeDinleAsync(u);
        await using var _ = hub;

        await u.CihazIstemcisi().DeleteAsync($"/api/ogrenciler/{TestVerisi.RizaliOgrenciNo}");
        var o = await olay.BekleAsync();

        Assert.Equal(oturumId, o.GetProperty("oturumId").GetInt32());
        Assert.Equal("ogrenci_silindi", o.GetProperty("neden").GetString());
    }

    [Fact]
    public async Task Dersten_cikarilinca_acik_oturuma_OturumListesiDegisti_dersten_cikarildi_gelir()
    {
        using var u = new TestUygulamasi();
        var (oturumId, hub, olay) = await ListeDinleAsync(u);
        await using var _ = hub;
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        await ayse.DeleteAsync($"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler/{TestVerisi.RizasizOgrenciId}");
        var o = await olay.BekleAsync();

        Assert.Equal(oturumId, o.GetProperty("oturumId").GetInt32());
        Assert.Equal("dersten_cikarildi", o.GetProperty("neden").GetString());
    }

    [Fact]
    public async Task Derse_eklenince_acik_oturuma_OturumListesiDegisti_derse_eklendi_gelir()
    {
        using var u = new TestUygulamasi();
        var (oturumId, hub, olay) = await ListeDinleAsync(u);
        await using var _ = hub;
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);

        await ayse.DerseEkleAsync(TestVerisi.AyseDersId, TestVerisi.BurakOgrencisiNo);
        var o = await olay.BekleAsync();

        Assert.Equal(oturumId, o.GetProperty("oturumId").GetInt32());
        Assert.Equal("derse_eklendi", o.GetProperty("neden").GetString());
    }

    [Fact]
    public async Task Degisiklik_olmayan_islem_ve_baska_ders_OturumListesiDegisti_gondermez()
    {
        using var u = new TestUygulamasi();
        var (_, hub, olay) = await ListeDinleAsync(u);
        await using var __ = hub;
        var ayse = await u.OgretmenIstemcisiAsync(TestVerisi.AyseEposta);
        var burak = await u.OgretmenIstemcisiAsync(TestVerisi.BurakEposta);
        await burak.OturumAcAsync(TestVerisi.BurakDersId);

        await ayse.DerseEkleAsync(TestVerisi.AyseDersId, TestVerisi.RizaliOgrenciNo);                       // zaten kayıtlı
        await ayse.DeleteAsync($"/api/dersler/{TestVerisi.AyseDersId}/ogrenciler/{TestVerisi.BurakOgrencisiId}"); // derste değil
        await u.CihazIstemcisi().DeleteAsync($"/api/ogrenciler/{TestVerisi.BurakOgrencisiNo}");             // Burak'ın dersi
        await Task.Delay(300);

        Assert.False(olay.Task.IsCompleted);
    }
}
