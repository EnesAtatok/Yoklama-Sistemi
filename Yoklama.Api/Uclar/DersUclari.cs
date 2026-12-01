using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Dto;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Hatalar;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Uclar;

internal static class DersUclari
{
    public static IEndpointRouteBuilder MapDersUclari(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/dersler").WithTags("Dersler");

        g.MapGet("", DersleriGetir)
            .RequireAuthorization(Politikalar.OgretmenVeyaCihaz)
            .WithName("DersleriGetir")
            .WithSummary("Öğretmen: kendi dersleri. Kamera: bütün dersler (öğrenci kaydında ders seçimi için).")
            .Produces<List<DersDto>>();

        g.MapGet("/{id:int}/ogrenciler", DersOgrencileriniGetir)
            .RequireAuthorization(Politikalar.OgretmenVeyaCihaz)
            .WithName("DersOgrencileriniGetir")
            .WithSummary("Derse kayıtlı öğrenciler (rıza durumu dahil), öğrenci numarasına göre sıralı.")
            .Produces<List<OgrenciDto>>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPost("/{id:int}/ogrenciler", OgrenciEkle)
            .RequireAuthorization(Politikalar.OgretmenVeyaCihaz)
            .WithName("DerseOgrenciEkle")
            .WithSummary("Kayıtlı öğrenciyi derse ekler (öğretmen: kendi dersine, kamera: kayıt ekranında seçilen derse). Zaten kayıtlıysa 200.")
            .Produces<OgrenciDto>(StatusCodes.Status201Created)
            .Produces<OgrenciDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapDelete("/{id:int}/ogrenciler/{ogrenciId:int}", OgrenciCikar)
            .RequireAuthorization(Politikalar.Ogretmen)
            .WithName("DerstenOgrenciCikar")
            .WithSummary("Öğrenciyi dersten çıkarır. Eski yoklama kayıtları silinmez ama yoklama listesinde ve raporlarda görünmez.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> OgrenciEkle(
        int id, DersOgrenciEkleIstegi istek, ClaimsPrincipal kullanici, Servisler.OgrenciServisi s, CancellationToken ct)
    {
        var sonuc = await s.DerseEkleAsync(kullanici, id, istek.OgrenciNo, ct);
        if (sonuc.Hata is not null) return sonuc.Hata.Yanit();
        return sonuc.Yeni
            ? TypedResults.Created($"/api/dersler/{id}/ogrenciler", sonuc.Deger)
            : TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> OgrenciCikar(
        int id, int ogrenciId, ClaimsPrincipal kullanici, Servisler.OgrenciServisi s, CancellationToken ct)
    {
        var hata = await s.DerstenCikarAsync(kullanici, id, ogrenciId, ct);
        return hata?.Yanit() ?? TypedResults.NoContent();
    }

    private static async Task<IResult> DersleriGetir(ClaimsPrincipal kullanici, YoklamaDbContext db, CancellationToken ct)
    {
        var dersler = await db.ErisilebilirDersler(kullanici)
            .AsNoTracking()
            .OrderBy(d => d.Kod)
            .Select(d => new DersDto(d.Id, d.Kod, d.Ad, d.OgretmenId))
            .ToListAsync(ct);
        return TypedResults.Ok(dersler);
    }

    private static async Task<IResult> DersOgrencileriniGetir(int id, ClaimsPrincipal kullanici, YoklamaDbContext db, CancellationToken ct)
    {
        if (!await db.ErisilebilirDersler(kullanici).AnyAsync(d => d.Id == id, ct))
            return Sorun.Bulunamadi("Ders bulunamadı.", SorunKodlari.DersBulunamadi);

        var ogrenciler = await db.DersOgrencileri
            .AsNoTracking()
            .Where(x => x.DersId == id)
            .Select(x => x.Ogrenci)
            .OrderBy(o => o.OgrenciNo)
            .Select(o => new OgrenciDto(o.Id, o.OgrenciNo, o.AdSoyad, o.RizaTarihi, o.RizaSurumu))
            .ToListAsync(ct);
        return TypedResults.Ok(ogrenciler);
    }
}
