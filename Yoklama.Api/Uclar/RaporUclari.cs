using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Yoklama.Api.Dto;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Hatalar;
using Yoklama.Api.Servisler;
using Yoklama.Ortak;

namespace Yoklama.Api.Uclar;

internal static class RaporUclari
{
    public static IEndpointRouteBuilder MapRaporUclari(this IEndpointRouteBuilder app)
    {
        // Geçmiş oturumlar: oturum grubunda dursun diye /api/oturumlar altında.
        app.MapGet("/api/oturumlar", Oturumlar)
            .WithTags("Oturumlar")
            .RequireAuthorization(Politikalar.Ogretmen)
            .WithName("OturumlariListele")
            .WithSummary("Öğretmenin oturumları (en yeni başta). dersId verilirse yalnızca o ders; başkasının dersi için 404.")
            .Produces<List<OturumDto>>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        var g = app.MapGroup("/api/raporlar").WithTags("Raporlar").RequireAuthorization(Politikalar.Ogretmen);

        g.MapGet("/ders/{id:int}", DersRaporu)
            .WithName("DersRaporu")
            .WithSummary("Dersin devam özeti: kapalı oturumlar, derse kayıtlı öğrenciler; gelmedi düzeltmesi devamsızlıktır.")
            .Produces<DersRaporOzetiDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/ders/{id:int}/excel", DersRaporuExcel)
            .WithName("DersRaporuExcel")
            .WithSummary("Ders raporu .xlsx. Dosya adı {DersKodu}_yoklama_{yyyy-MM-dd}.xlsx; tarih/saatler Türkiye saati.")
            .Produces<FileResult>(StatusCodes.Status200OK, ExcelServisi.IcerikTuru)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> Oturumlar(int? dersId, ClaimsPrincipal k, RaporServisi s, CancellationToken ct)
    {
        var sonuc = await s.OturumlariListeleAsync(k, dersId, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> DersRaporu(int id, ClaimsPrincipal k, RaporServisi s, CancellationToken ct)
    {
        var sonuc = await s.DersRaporuAsync(k, id, ct);
        return sonuc.Hata?.Yanit() ?? TypedResults.Ok(sonuc.Deger);
    }

    private static async Task<IResult> DersRaporuExcel(int id, ClaimsPrincipal k, RaporServisi s, ExcelServisi excel, CancellationToken ct)
    {
        var veri = await s.VeriAsync(k, id, ct);
        if (veri is null) return Sorun.Bulunamadi("Ders bulunamadı.", SorunKodlari.DersBulunamadi);

        // TypedResults.File, Content-Disposition'a hem ASCII "filename" hem UTF-8 "filename*" yazar (RFC 6266),
        // böylece Türkçe karakterli ders kodu başlığı bozmaz.
        return TypedResults.File(excel.Olustur(veri), ExcelServisi.IcerikTuru, excel.DosyaAdi(veri));
    }
}
