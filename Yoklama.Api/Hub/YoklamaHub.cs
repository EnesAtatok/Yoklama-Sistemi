using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Dto;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Hub;

/// <summary>
/// /hub/yoklama. Panel bağlanır (JWT, access_token sorgu parametresi), sonra
/// OturumaAboneOl(oturumId) ile yalnızca kendi açık oturumunun grubuna katılır.
/// </summary>
[Authorize(Policy = Politikalar.Ogretmen)]
public sealed class YoklamaHub(YoklamaDbContext db) : Microsoft.AspNetCore.SignalR.Hub
{
    public const string Yol = "/hub/yoklama";

    public static string GrupAdi(int oturumId) => $"oturum-{oturumId}";

    /// <summary>Oturumun canlı yayınına abone olur. Oturum öğretmene ait değilse ya da kapalıysa HubException.</summary>
    public async Task OturumaAboneOl(int oturumId)
    {
        var ogretmenId = Context.User?.OgretmenIdGetir()
                         ?? throw new HubException("Giriş yapmanız gerekiyor.");

        var durum = await db.Oturumlar.AsNoTracking()
            .Where(o => o.Id == oturumId && o.Ders.OgretmenId == ogretmenId)
            .Select(o => (OturumDurumu?)o.Durum)
            .FirstOrDefaultAsync(Context.ConnectionAborted);

        if (durum is null)
            throw new HubException("Oturum bulunamadı.");
        if (durum == OturumDurumu.Kapali)
            throw new HubException("Oturum kapalı; canlı yayın yalnızca açık oturumlarda var.");

        await Groups.AddToGroupAsync(Context.ConnectionId, GrupAdi(oturumId), Context.ConnectionAborted);
    }

    /// <summary>Oturumun canlı yayınından ayrılır.</summary>
    public Task OturumdanAyril(int oturumId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GrupAdi(oturumId), Context.ConnectionAborted);
}

/// <summary>Uçlardan hub gruplarına olay gönderir. Bildirim hatası isteği bozmaz.</summary>
public sealed class YoklamaBildirici(IHubContext<YoklamaHub> hub, ILogger<YoklamaBildirici> logger)
{
    public const string YoklamaAlindi = "YoklamaAlindi";
    public const string YoklamaGeriAlindi = "YoklamaGeriAlindi";
    public const string OturumListesiDegisti = "OturumListesiDegisti";
    public const string OturumBitti = "OturumBitti";

    /// <summary>Kayıt geldi ise YoklamaAlindi, gelmedi ise YoklamaGeriAlindi gönderir.</summary>
    public async Task BildirAsync(YoklamaKaydiDto kayit)
    {
        var olay = kayit.Olay();
        var ad = olay.Geldi ? YoklamaAlindi : YoklamaGeriAlindi;
        try
        {
            await hub.Clients.Group(YoklamaHub.GrupAdi(olay.OturumId)).SendAsync(ad, olay);
        }
        catch (Exception hata)
        {
            logger.LogWarning(hata, "{Olay} bildirimi gönderilemedi (oturum {OturumId}).", ad, olay.OturumId);
        }
    }

    /// <summary>Oturumun grubuna OturumBitti gönderir.</summary>
    public async Task OturumBittiAsync(int oturumId, DateTime bitis)
    {
        try
        {
            await hub.Clients.Group(YoklamaHub.GrupAdi(oturumId)).SendAsync(OturumBitti, new OturumBittiOlayi(oturumId, bitis));
        }
        catch (Exception hata)
        {
            logger.LogWarning(hata, "{Olay} bildirimi gönderilemedi (oturum {OturumId}).", OturumBitti, oturumId);
        }
    }

    /// <summary>Verilen açık oturumların gruplarına OturumListesiDegisti gönderir.</summary>
    public async Task ListeDegistiAsync(IEnumerable<int> oturumIdleri, string neden)
    {
        foreach (var oturumId in oturumIdleri.Distinct())
        {
            try
            {
                await hub.Clients.Group(YoklamaHub.GrupAdi(oturumId))
                    .SendAsync(OturumListesiDegisti, new OturumListesiDegistiOlayi(oturumId, neden));
            }
            catch (Exception hata)
            {
                logger.LogWarning(hata, "{Olay} bildirimi gönderilemedi (oturum {OturumId}).", OturumListesiDegisti, oturumId);
            }
        }
    }
}
