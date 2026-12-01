using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Tests.Altyapi;

public static class TestYardimcilari
{
    public static async Task<OturumDto> OturumAcAsync(this HttpClient ogretmen, int dersId)
    {
        var yanit = await ogretmen.PostAsJsonAsync("/api/oturumlar", new { dersId });
        Assert.Equal(HttpStatusCode.Created, yanit.StatusCode);
        return (await yanit.Content.ReadFromJsonAsync<OturumDto>(OrtakJson.Secenekler))!;
    }

    /// <summary>Geçmişte yaşanmış, kapanmış bir oturumu doğrudan veritabanına ekler.</summary>
    public static Task<int> KapaliOturumEkleAsync(this TestUygulamasi u, int dersId, DateTime baslangic, DateTime bitis) =>
        u.DbIleAsync(async db =>
        {
            var o = new Oturum { DersId = dersId, Baslangic = baslangic, Bitis = bitis, Durum = OturumDurumu.Kapali };
            db.Oturumlar.Add(o);
            await db.SaveChangesAsync();
            return o.Id;
        });

    public static Task<HttpResponseMessage> YoklamaGonderAsync(
        this HttpClient cihaz, int oturumId, string ogrenciNo, DateTimeOffset? zaman = null, double? mesafe = 42.5) =>
        cihaz.PostAsJsonAsync("/api/yoklama", new YoklamaGonderIstegi
        {
            OturumId = oturumId,
            OgrenciNo = ogrenciNo,
            Zaman = zaman,
            Mesafe = mesafe
        }, OrtakJson.Secenekler);

    public static Task<HttpResponseMessage> ElleDuzeltAsync(this HttpClient ogretmen, int oturumId, int ogrenciId, bool geldi) =>
        ogretmen.PutAsJsonAsync($"/api/oturumlar/{oturumId}/yoklama/{ogrenciId}", new { geldi, kaynak = "elle" });

    public static Task<HttpResponseMessage> OgrenciKaydetAsync(
        this HttpClient cihaz, string ogrenciNo, string adSoyad, bool rizaVerildi = true, string? rizaSurumu = "v1") =>
        cihaz.PostAsJsonAsync("/api/ogrenciler", new OgrenciKayitIstegi
        {
            OgrenciNo = ogrenciNo,
            AdSoyad = adSoyad,
            RizaVerildi = rizaVerildi,
            RizaSurumu = rizaSurumu
        }, OrtakJson.Secenekler);

    public static Task<HttpResponseMessage> OgrenciGuncelleAsync(
        this HttpClient cihaz, string ogrenciNo, string adSoyad, bool rizaVerildi, string? rizaSurumu = "v1") =>
        cihaz.PutAsJsonAsync($"/api/ogrenciler/{ogrenciNo}", new OgrenciGuncellemeIstegi
        {
            AdSoyad = adSoyad,
            RizaVerildi = rizaVerildi,
            RizaSurumu = rizaSurumu
        }, OrtakJson.Secenekler);

    public static Task<HttpResponseMessage> DerseEkleAsync(this HttpClient ogretmen, int dersId, string ogrenciNo) =>
        ogretmen.PostAsJsonAsync($"/api/dersler/{dersId}/ogrenciler", new { ogrenciNo });

    public static async Task<T> OkuAsync<T>(this HttpResponseMessage yanit) =>
        (await yanit.Content.ReadFromJsonAsync<T>(OrtakJson.Secenekler))!;

    /// <summary>
    /// Gerçek SignalR bağlantısı: negotiate HTTP ile (Authorization başlığı), ardından WebSocket.
    /// .NET istemcisi WebSocket'te token'ı başlıkla yollar; tarayıcı (panel) ise başlık koyamadığı için
    /// access_token sorgu parametresiyle yollar. Burada tarayıcı taklit edilir: token adrese eklenir,
    /// başlık eklenmez. Böylece sunucunun sorgu parametresini okuyan yolu sınanır.
    /// </summary>
    public static async Task<HubConnection> HubBaglantisiAsync(this TestUygulamasi u, string token)
    {
        var sunucu = u.Server;
        var baglanti = new HubConnectionBuilder()
            .WithUrl(new Uri(sunucu.BaseAddress, "hub/yoklama"), o =>
            {
                o.Transports = HttpTransportType.WebSockets;
                o.AccessTokenProvider = () => Task.FromResult<string?>(token);
                o.HttpMessageHandlerFactory = _ => sunucu.CreateHandler();
                o.WebSocketFactory = async (ctx, ct) =>
                {
                    var adres = new UriBuilder(ctx.Uri)
                    {
                        Query = ctx.Uri.Query.TrimStart('?') + "&access_token=" + Uri.EscapeDataString(token)
                    }.Uri;
                    return await sunucu.CreateWebSocketClient().ConnectAsync(adres, ct);
                };
            })
            .AddJsonProtocol(o => OrtakJson.Uygula(o.PayloadSerializerOptions))
            .Build();
        await baglanti.StartAsync();
        return baglanti;
    }

    public static async Task<T> BekleAsync<T>(this TaskCompletionSource<T> tcs, int saniye = 5)
    {
        var bitti = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(saniye)));
        Assert.True(bitti == tcs.Task, $"Olay {saniye} sn içinde gelmedi.");
        return await tcs.Task;
    }

    public static IServiceScope Kapsam(this TestUygulamasi u) => u.Services.CreateScope();
}
