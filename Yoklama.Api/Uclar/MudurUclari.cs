using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Dto;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Hatalar;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Uclar;

/// <summary>
/// Müdür paneli: öğretmenleri ve bütün dersleri görür, yeni ders oluşturur, dersi bir öğretmene atar.
/// Her dersin tek öğretmeni vardır; atama dersi önceki öğretmenden alır. Müdür hesabına ders atanmaz.
/// </summary>
internal static class MudurUclari
{
    private const int KodEnUzun = 20, AdEnUzun = 200;

    public static IEndpointRouteBuilder MapMudurUclari(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/mudur").WithTags("Müdür").RequireAuthorization(Politikalar.Mudur);

        g.MapGet("/ogretmenler", OgretmenleriGetir)
            .WithName("MudurOgretmenleriGetir")
            .WithSummary("Bütün öğretmenler (müdür hesapları hariç), ada göre sıralı.")
            .Produces<List<MudurOgretmenDto>>();

        g.MapGet("/dersler", DersleriGetir)
            .WithName("MudurDersleriGetir")
            .WithSummary("Bütün dersler: öğretmeni, öğrenci sayısı ve açık oturumu olup olmadığı; koda göre sıralı.")
            .Produces<List<MudurDersDto>>();

        g.MapPost("/dersler", DersOlustur)
            .WithName("MudurDersOlustur")
            .WithSummary("Yeni ders oluşturur ve bir öğretmene atar. Kod büyük harfe çevrilir ve benzersiz olmalı.")
            .Produces<MudurDersDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPut("/dersler/{id:int}/ogretmen", DersAta)
            .WithName("MudurDersAta")
            .WithSummary("Dersi bir öğretmene atar (önceki öğretmen dersi artık görmez). Açık oturumu olan ders atanamaz (409).")
            .Produces<MudurDersDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<IResult> OgretmenleriGetir(YoklamaDbContext db, CancellationToken ct)
    {
        var liste = await db.Ogretmenler.AsNoTracking()
            .Where(o => o.Rol == Roller.Ogretmen)
            .OrderBy(o => o.AdSoyad)
            .Select(o => new MudurOgretmenDto(o.Id, o.AdSoyad, o.Eposta))
            .ToListAsync(ct);
        return TypedResults.Ok(liste);
    }

    private static async Task<IResult> DersleriGetir(YoklamaDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await DersSorgusu(db.Dersler.OrderBy(d => d.Kod)).ToListAsync(ct));

    private static async Task<IResult> DersOlustur(DersOlusturIstegi istek, YoklamaDbContext db, CancellationToken ct)
    {
        var kod = (istek.Kod ?? "").Trim().ToUpperInvariant();
        var ad = (istek.Ad ?? "").Trim();
        var hatalar = new Dictionary<string, string[]>();
        if (kod.Length == 0) hatalar["kod"] = ["Ders kodu boş olamaz."];
        else if (kod.Length > KodEnUzun) hatalar["kod"] = [$"Ders kodu en çok {KodEnUzun} karakter olabilir."];
        if (ad.Length == 0) hatalar["ad"] = ["Ders adı boş olamaz."];
        else if (ad.Length > AdEnUzun) hatalar["ad"] = [$"Ders adı en çok {AdEnUzun} karakter olabilir."];
        if (!await OgretmenVarMi(db, istek.OgretmenId, ct)) hatalar["ogretmenId"] = ["Dersi verecek öğretmeni seçin."];
        if (hatalar.Count > 0) return Sorun.Dogrulama(hatalar);

        if (await db.Dersler.AnyAsync(d => d.Kod == kod, ct))
            return KodKullanimda(kod);

        var ders = new Ders { Kod = kod, Ad = ad, OgretmenId = istek.OgretmenId };
        db.Dersler.Add(ders);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (TekilIhlal.Mi(e))
        {
            return KodKullanimda(kod); // aynı kod eşzamanlı eklendi
        }

        var dto = await DersSorgusu(db.Dersler.Where(d => d.Id == ders.Id)).SingleAsync(ct);
        return TypedResults.Created($"/api/mudur/dersler/{ders.Id}", dto);
    }

    private static async Task<IResult> DersAta(int id, DersAtamaIstegi istek, YoklamaDbContext db, CancellationToken ct)
    {
        var ders = await db.Dersler.SingleOrDefaultAsync(d => d.Id == id, ct);
        if (ders is null) return Sorun.Bulunamadi("Ders bulunamadı.", SorunKodlari.DersBulunamadi);

        if (!await OgretmenVarMi(db, istek.OgretmenId, ct))
            return Sorun.Dogrulama(new Dictionary<string, string[]> { ["ogretmenId"] = ["Öğretmen bulunamadı."] });

        if (ders.OgretmenId != istek.OgretmenId)
        {
            // Açık oturum, dersi başlatan öğretmenin ekranında sürerken başka öğretmene geçmesin.
            if (await db.Oturumlar.AnyAsync(o => o.DersId == id && o.Durum == OturumDurumu.Acik, ct))
                return Sorun.Cakisma("Bu dersin açık bir oturumu var. Önce oturum bitirilmeli, sonra ders başka öğretmene atanabilir.",
                    SorunKodlari.AcikOturumVar);

            ders.OgretmenId = istek.OgretmenId;
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Ok(await DersSorgusu(db.Dersler.Where(d => d.Id == id)).SingleAsync(ct));
    }

    /// <summary>Süzme ve sıralama bu çağrıdan önce yapılmalı: projeksiyon sonrası alanlar SQL'e çevrilemez.</summary>
    private static IQueryable<MudurDersDto> DersSorgusu(IQueryable<Ders> dersler) =>
        dersler.AsNoTracking().Select(d => new MudurDersDto(
            d.Id, d.Kod, d.Ad, d.OgretmenId, d.Ogretmen.AdSoyad,
            d.Ogrenciler.Count,
            d.Oturumlar.Any(o => o.Durum == OturumDurumu.Acik)));

    private static Task<bool> OgretmenVarMi(YoklamaDbContext db, int ogretmenId, CancellationToken ct) =>
        db.Ogretmenler.AnyAsync(o => o.Id == ogretmenId && o.Rol == Roller.Ogretmen, ct);

    private static IResult KodKullanimda(string kod) =>
        Sorun.Cakisma($"{kod} kodlu bir ders zaten var.", SorunKodlari.DersKoduKullanimda);
}
