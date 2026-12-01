using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Dto;
using Yoklama.Api.Hatalar;
using Yoklama.Api.Uclar;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Servisler;

/// <summary>Geçmiş oturumlar ve ders raporları.</summary>
public sealed class RaporServisi(YoklamaDbContext db)
{
    /// <summary>
    /// Öğretmenin oturumları, en yeni başta. dersId verilirse yalnızca o dersin oturumları; ders öğretmene ait
    /// değilse 404. dersId verilmezse öğretmenin tüm derslerinin oturumları.
    /// </summary>
    public async Task<Sonuc<List<OturumDto>>> OturumlariListeleAsync(ClaimsPrincipal kullanici, int? dersId, CancellationToken ct)
    {
        if (dersId is int id && !await db.ErisilebilirDersler(kullanici).AnyAsync(d => d.Id == id, ct))
            return Hata.Bulunamadi(SorunKodlari.DersBulunamadi, "Ders bulunamadı.");

        var sorgu = db.ErisilebilirOturumlar(kullanici).AsNoTracking();
        if (dersId is int d2) sorgu = sorgu.Where(o => o.DersId == d2);

        var liste = await sorgu
            .OrderByDescending(o => o.Baslangic).ThenByDescending(o => o.Id)
            .Select(o => new OturumDto(o.Id, o.DersId, o.Baslangic, o.Bitis, o.Durum))
            .ToListAsync(ct);
        return Sonuc<List<OturumDto>>.Tamam(liste);
    }

    public async Task<Sonuc<DersRaporOzetiDto>> DersRaporuAsync(ClaimsPrincipal kullanici, int dersId, CancellationToken ct)
    {
        var veri = await VeriAsync(kullanici, dersId, ct);
        return veri is null ? DersYok() : Sonuc<DersRaporOzetiDto>.Tamam(veri.Ozet());
    }

    /// <summary>Excel için raporun tüm ayrıntısı (oturumlar, öğrenciler, kayıtlar). Ders erişilemiyorsa null.</summary>
    public async Task<RaporVerisi?> VeriAsync(ClaimsPrincipal kullanici, int dersId, CancellationToken ct)
    {
        var ders = await db.ErisilebilirDersler(kullanici).AsNoTracking().FirstOrDefaultAsync(d => d.Id == dersId, ct);
        if (ders is null) return null;

        var oturumlar = await db.Oturumlar.AsNoTracking()
            .Where(o => o.DersId == dersId && o.Durum == OturumDurumu.Kapali)
            .OrderBy(o => o.Baslangic).ThenBy(o => o.Id)
            .ToListAsync(ct);

        // Yalnızca şu an derse kayıtlı öğrenciler (dersten çıkarılanların eski kayıtları rapora girmez).
        var ogrenciler = await db.DersOgrencileri.AsNoTracking()
            .Where(x => x.DersId == dersId)
            .Select(x => x.Ogrenci)
            .OrderBy(o => o.OgrenciNo)
            .ToListAsync(ct);

        var kayitlar = await db.Yoklamalar.AsNoTracking()
            .Where(y => y.Oturum.DersId == dersId && y.Oturum.Durum == OturumDurumu.Kapali
                        && db.DersOgrencileri.Any(x => x.DersId == dersId && x.OgrenciId == y.OgrenciId))
            .Include(y => y.DuzeltenOgretmen)
            .ToListAsync(ct);

        return new RaporVerisi(ders, oturumlar, ogrenciler, kayitlar);
    }

    private static Hata DersYok() => Hata.Bulunamadi(SorunKodlari.DersBulunamadi, "Ders bulunamadı.");
}

/// <summary>Rapor ve Excel'in ortak hesabı. Sayılar yalnızca burada hesaplanır.</summary>
public sealed record RaporVerisi(Ders Ders, List<Oturum> Oturumlar, List<Ogrenci> Ogrenciler, List<YoklamaKaydi> Kayitlar)
{
    private readonly Dictionary<(int OturumId, int OgrenciId), YoklamaKaydi> _kayit =
        Kayitlar.ToDictionary(k => (k.OturumId, k.OgrenciId));

    public YoklamaKaydi? Kayit(int oturumId, int ogrenciId) => _kayit.GetValueOrDefault((oturumId, ogrenciId));

    public DersRaporOzetiDto Ozet()
    {
        var toplam = Oturumlar.Count;
        var satirlar = Ogrenciler.Select(o =>
        {
            var katildi = Kayitlar.Count(k => k.OgrenciId == o.Id && k.Geldi);
            var yuzde = toplam == 0 ? 0 : Math.Round(katildi * 100.0 / toplam, 1);
            return new DersRaporOgrenciDto(o.Id, o.OgrenciNo, o.AdSoyad, katildi, toplam - katildi, yuzde);
        }).ToList();
        return new DersRaporOzetiDto(Ders.Id, Ders.Kod, Ders.Ad, toplam, satirlar);
    }
}
