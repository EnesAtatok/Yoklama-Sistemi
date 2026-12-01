using Yoklama.Api.Guvenlik;
using Yoklama.Api.Servisler;
using Yoklama.Ortak;

namespace Yoklama.Api.Uclar;

/// <summary>Kamera bilgisayarındaki öğrenci kayıt ekranının (K4) uçları.</summary>
internal static class OgrenciUclari
{
    public static IEndpointRouteBuilder MapOgrenciUclari(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/ogrenciler").WithTags("Öğrenciler").RequireAuthorization(Politikalar.Cihaz);

        g.MapPost("", Kaydet)
            .WithName("OgrenciKaydet")
            .WithSummary("Yeni öğrenci. Aynı numara ve aynı ad soyad tekrar gelirse 200 ve mevcut kayıt; farklı ad soyadla 409 OGRENCI_NO_KULLANIMDA.")
            .Produces<OgrenciDto>(StatusCodes.Status201Created)
            .Produces<OgrenciDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapGet("/{ogrenciNo}", Getir)
            .WithName("OgrenciGetir")
            .WithSummary("Numarayla öğrenci (kayıt ekranı: numara kayıtlı mı, ad soyad ne).")
            .Produces<OgrenciDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/{ogrenciNo}", Guncelle)
            .WithName("OgrenciGuncelle")
            .WithSummary("Ad soyad ve rıza güncellemesi. Rıza verilince tarih sunucu saatinden yazılır; geri alınınca tarih ve sürüm boşalır.")
            .Produces<OgrenciDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapDelete("/{ogrenciNo}", Sil)
            .WithName("OgrenciSil")
            .WithSummary("Öğrenciyi, ders kayıtlarını ve tüm yoklama kayıtlarını siler (KVKK). Öğrenci yoksa 404: kamera bunu 'zaten silinmiş' sayabilir.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> Kaydet(OgrenciKayitIstegi istek, OgrenciServisi s, CancellationToken ct)
    {
        var sonuc = await s.KaydetAsync(istek, ct);
        if (sonuc.Hata is not null) return sonuc.Hata.Yanit();
        return sonuc.Yeni
            ? TypedResults.Created($"/api/ogrenciler/{sonuc.Deger!.OgrenciNo}", sonuc.Deger)
            : TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> Getir(string ogrenciNo, OgrenciServisi s, CancellationToken ct)
    {
        var sonuc = await s.GetirAsync(ogrenciNo, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> Guncelle(string ogrenciNo, OgrenciGuncellemeIstegi istek, OgrenciServisi s, CancellationToken ct)
    {
        var sonuc = await s.GuncelleAsync(ogrenciNo, istek, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> Sil(string ogrenciNo, OgrenciServisi s, CancellationToken ct)
    {
        var hata = await s.SilAsync(ogrenciNo, ct);
        return hata?.Yanit() ?? TypedResults.NoContent();
    }
}
