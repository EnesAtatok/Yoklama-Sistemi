using System.Security.Claims;
using Yoklama.Api.Dto;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Servisler;
using Yoklama.Ortak;

namespace Yoklama.Api.Uclar;

internal static class OturumUclari
{
    public static IEndpointRouteBuilder MapOturumUclari(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/oturumlar").WithTags("Oturumlar");

        g.MapPost("", Baslat)
            .RequireAuthorization(Politikalar.Ogretmen)
            .WithName("OturumBaslat")
            .WithSummary("Derste yoklama oturumu başlatır. Bir derste aynı anda tek açık oturum olur.")
            .Produces<OturumDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPost("/{id:int}/bitir", Bitir)
            .RequireAuthorization(Politikalar.Ogretmen)
            .WithName("OturumBitir")
            .WithSummary("Oturumu kapatır. Zaten kapalıysa olduğu gibi döner.")
            .Produces<OturumDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/aktif", Aktif)
            .RequireAuthorization(Politikalar.Cihaz)
            .WithName("AktifOturumlar")
            .WithSummary("Açık oturumlar (kamera hangi oturuma yazacağını buradan seçer).")
            .Produces<List<AktifOturumDto>>();

        g.MapGet("/{id:int}/gelenler", Gelenler)
            .RequireAuthorization(Politikalar.Cihaz)
            .WithName("KameraOturumDurumu")
            .WithSummary("Kamera için oturumun güncel durumu: şu an 'geldi' olanlar ve dersin öğrenci sayısı. "
                         + "Öğretmenin panelden geri aldığı öğrenci listede yer almaz.")
            .Produces<KameraOturumDurumuDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/{id:int}/yoklama", Yoklama)
            .RequireAuthorization(Politikalar.Ogretmen)
            .WithName("OturumYoklamasi")
            .WithSummary("Oturumun geldi/gelmedi listesi: derse kayıtlı tüm öğrenciler ve özet sayılar.")
            .Produces<OturumYoklamaDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/{id:int}/yoklama/{ogrenciId:int}", ElleDuzelt)
            .RequireAuthorization(Politikalar.Ogretmen)
            .WithName("ElleYoklamaDuzelt")
            .WithSummary("Elle düzeltme: geldi/gelmedi işaretler. Kayıt silinmez; kaynak 'elle' olur, düzelten ve zamanı saklanır.")
            .Produces<YoklamaKaydiDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<IResult> Baslat(OturumBaslatIstegi istek, ClaimsPrincipal k, YoklamaServisi s, CancellationToken ct)
    {
        var sonuc = await s.OturumBaslatAsync(k, istek.DersId, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Created($"/api/oturumlar/{sonuc.Deger!.Id}/yoklama", sonuc.Deger);
    }

    private static async Task<IResult> Bitir(int id, ClaimsPrincipal k, YoklamaServisi s, CancellationToken ct)
    {
        var sonuc = await s.OturumBitirAsync(k, id, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> Aktif(YoklamaServisi s, CancellationToken ct) =>
        TypedResults.Ok(await s.AktifOturumlarAsync(ct));

    private static async Task<IResult> Gelenler(int id, YoklamaServisi s, CancellationToken ct)
    {
        var sonuc = await s.KameraOturumDurumuAsync(id, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> Yoklama(int id, ClaimsPrincipal k, YoklamaServisi s, CancellationToken ct)
    {
        var sonuc = await s.OturumYoklamasiAsync(k, id, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> ElleDuzelt(
        int id, int ogrenciId, ElleYoklamaDuzeltmeIstegi istek, ClaimsPrincipal k, YoklamaServisi s, CancellationToken ct)
    {
        var sonuc = await s.ElleDuzeltAsync(k, id, ogrenciId, istek.Geldi, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Ok(sonuc.Deger);
    }
}
