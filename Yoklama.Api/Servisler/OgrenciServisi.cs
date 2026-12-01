using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Yoklama.Api.Dto;
using Yoklama.Api.Hatalar;
using Yoklama.Api.Hub;
using Yoklama.Api.Uclar;
using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Servisler;

/// <summary>Öğrenci kaydı (kamera) ve ders kayıtları (panel).</summary>
public sealed partial class OgrenciServisi(
    YoklamaDbContext db, YoklamaBildirici bildirici, TimeProvider saat, ILogger<OgrenciServisi> logger)
{
    public const int AdSoyadEnFazla = 100;
    public const int RizaSurumuEnFazla = 20;

    private DateTime Simdi => saat.GetUtcNow().UtcDateTime;

    // ---------------------------------------------------------------- Öğrenci (kamera)

    /// <summary>
    /// Yeni öğrenci. Aynı numara + aynı ad soyad tekrar gelirse mevcut kayıt döner (Yeni=false), rıza alanları
    /// değiştirilmez (bunun için PUT). Aynı numara + farklı ad soyad: 409 OGRENCI_NO_KULLANIMDA.
    /// </summary>
    public async Task<Sonuc<OgrenciDto>> KaydetAsync(OgrenciKayitIstegi istek, CancellationToken ct)
    {
        var no = (istek.OgrenciNo ?? "").Trim();
        var ad = AdiDuzenle(istek.AdSoyad);
        var hata = NoHatasi(no) ?? AdHatasi(ad) ?? RizaHatasi(istek.RizaVerildi, istek.RizaSurumu);
        if (hata is not null) return hata;

        var mevcut = await db.Ogrenciler.AsNoTracking().FirstOrDefaultAsync(o => o.OgrenciNo == no, ct);
        if (mevcut is not null) return TekrarSonucu(mevcut, ad);

        var ogrenci = new Ogrenci { OgrenciNo = no, AdSoyad = ad };
        RizaUygula(ogrenci, istek.RizaVerildi, istek.RizaSurumu);
        db.Ogrenciler.Add(ogrenci);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (TekilIhlal.Mi(e))
        {
            logger.LogInformation(e, "Eşzamanlı öğrenci kaydı: {OgrenciNo} için tekil indeks devreye girdi.", no);
            db.ChangeTracker.Clear();
            var diger = await db.Ogrenciler.AsNoTracking().FirstAsync(o => o.OgrenciNo == no, ct);
            return TekrarSonucu(diger, ad);
        }
        return Sonuc<OgrenciDto>.Tamam(ogrenci.Dto(), yeni: true);
    }

    private static Sonuc<OgrenciDto> TekrarSonucu(Ogrenci mevcut, string ad) =>
        mevcut.AdSoyad == ad
            ? Sonuc<OgrenciDto>.Tamam(mevcut.Dto())
            : Hata.Cakisma(SorunKodlari.OgrenciNoKullanimda,
                $"{mevcut.OgrenciNo} numarası başka bir ad soyadla kayıtlı. Numara yanlışsa düzeltin; ad değiştiyse PUT /api/ogrenciler/{mevcut.OgrenciNo} kullanın.");

    public async Task<Sonuc<OgrenciDto>> GetirAsync(string ogrenciNo, CancellationToken ct)
    {
        var o = await db.Ogrenciler.AsNoTracking().FirstOrDefaultAsync(x => x.OgrenciNo == ogrenciNo.Trim(), ct);
        return o is null ? OgrenciYok(ogrenciNo) : Sonuc<OgrenciDto>.Tamam(o.Dto());
    }

    /// <summary>
    /// Ad ve rıza güncellemesi. Rıza zaten verilmişse ve sürüm aynıysa ilk rıza tarihi korunur; rıza ilk kez verilirse
    /// ya da sürüm değişirse tarih sunucu saatinden yazılır. Rıza geri alınınca tarih ve sürüm boşalır.
    /// Geçmiş yoklama kayıtlarına dokunulmaz; yalnızca bundan sonraki kamera kayıtları reddedilir.
    /// </summary>
    public async Task<Sonuc<OgrenciDto>> GuncelleAsync(string ogrenciNo, OgrenciGuncellemeIstegi istek, CancellationToken ct)
    {
        var ad = AdiDuzenle(istek.AdSoyad);
        var hata = AdHatasi(ad) ?? RizaHatasi(istek.RizaVerildi, istek.RizaSurumu);
        if (hata is not null) return hata;

        var ogrenci = await db.Ogrenciler.FirstOrDefaultAsync(o => o.OgrenciNo == ogrenciNo.Trim(), ct);
        if (ogrenci is null) return OgrenciYok(ogrenciNo);

        ogrenci.AdSoyad = ad;
        RizaUygula(ogrenci, istek.RizaVerildi, istek.RizaSurumu);
        await db.SaveChangesAsync(ct);
        return Sonuc<OgrenciDto>.Tamam(ogrenci.Dto());
    }

    /// <summary>Öğrenciyi siler; ders kayıtları ve yoklama kayıtları veritabanında cascade ile silinir (KVKK).</summary>
    public async Task<Hata?> SilAsync(string ogrenciNo, CancellationToken ct)
    {
        var no = ogrenciNo.Trim();
        // Silmeden önce: öğrencinin kayıtlı olduğu derslerin açık oturumları (sonra ders kaydı da silinmiş olur).
        var acikOturumlar = await db.Oturumlar
            .Where(o => o.Durum == OturumDurumu.Acik
                        && db.DersOgrencileri.Any(x => x.DersId == o.DersId && x.Ogrenci.OgrenciNo == no))
            .Select(o => o.Id)
            .ToListAsync(ct);

        var silinen = await db.Ogrenciler.Where(o => o.OgrenciNo == no).ExecuteDeleteAsync(ct);
        if (silinen == 0) return OgrenciYok(no).Hata;

        logger.LogInformation("Öğrenci silindi (ders ve yoklama kayıtlarıyla birlikte): {OgrenciNo}", no);
        await bildirici.ListeDegistiAsync(acikOturumlar, ListeDegisimNedeni.OgrenciSilindi);
        return null;
    }

    private void RizaUygula(Ogrenci ogrenci, bool rizaVerildi, string? surum)
    {
        if (!rizaVerildi)
        {
            ogrenci.RizaTarihi = null;
            ogrenci.RizaSurumu = null;
            return;
        }
        surum = surum!.Trim();
        if (ogrenci.RizaTarihi is null || ogrenci.RizaSurumu != surum)
        {
            ogrenci.RizaTarihi = Simdi;
            ogrenci.RizaSurumu = surum;
        }
    }

    // ---------------------------------------------------------------- Ders kayıtları (panel)

    /// <summary>Öğrenciyi derse ekler. Zaten kayıtlıysa mevcut durum döner (Yeni=false).</summary>
    public async Task<Sonuc<OgrenciDto>> DerseEkleAsync(ClaimsPrincipal kullanici, int dersId, string ogrenciNo, CancellationToken ct)
    {
        var no = (ogrenciNo ?? "").Trim();
        if (NoHatasi(no) is { } noHatasi) return noHatasi;
        if (!await db.ErisilebilirDersler(kullanici).AnyAsync(d => d.Id == dersId, ct))
            return Hata.Bulunamadi(SorunKodlari.DersBulunamadi, "Ders bulunamadı.");

        var ogrenci = await db.Ogrenciler.AsNoTracking().FirstOrDefaultAsync(o => o.OgrenciNo == no, ct);
        if (ogrenci is null)
            return Hata.Bulunamadi(SorunKodlari.OgrenciBulunamadi,
                $"{no} numaralı öğrenci bulunamadı. Öğrenci önce kamera bilgisayarındaki kayıt ekranından kaydedilmeli.");

        if (await db.DersOgrencileri.AnyAsync(x => x.DersId == dersId && x.OgrenciId == ogrenci.Id, ct))
            return Sonuc<OgrenciDto>.Tamam(ogrenci.Dto());

        db.DersOgrencileri.Add(new DersOgrenci { DersId = dersId, OgrenciId = ogrenci.Id });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (TekilIhlal.Mi(e))
        {
            logger.LogInformation(e, "Eşzamanlı ders kaydı: ders {DersId}, öğrenci {OgrenciNo}.", dersId, no);
            return Sonuc<OgrenciDto>.Tamam(ogrenci.Dto()); // olayı ekleyen diğer istek gönderir
        }
        await bildirici.ListeDegistiAsync(await AcikOturumlarAsync(dersId, ct), ListeDegisimNedeni.DerseEklendi);
        return Sonuc<OgrenciDto>.Tamam(ogrenci.Dto(), yeni: true);
    }

    /// <summary>
    /// Öğrenciyi dersten çıkarır. O dersteki eski yoklama kayıtları silinmez; öğrenci derse kayıtlı olmadığı sürece
    /// oturum yoklama listesinde ve raporlarda görünmez. Yeniden eklenirse eski kayıtları yine görünür.
    /// Zaten kayıtlı değilse de başarılı sayılır.
    /// </summary>
    public async Task<Hata?> DerstenCikarAsync(ClaimsPrincipal kullanici, int dersId, int ogrenciId, CancellationToken ct)
    {
        if (!await db.ErisilebilirDersler(kullanici).AnyAsync(d => d.Id == dersId, ct))
            return Hata.Bulunamadi(SorunKodlari.DersBulunamadi, "Ders bulunamadı.");

        var silinen = await db.DersOgrencileri.Where(x => x.DersId == dersId && x.OgrenciId == ogrenciId).ExecuteDeleteAsync(ct);
        if (silinen > 0)
            await bildirici.ListeDegistiAsync(await AcikOturumlarAsync(dersId, ct), ListeDegisimNedeni.DerstenCikarildi);
        return null;
    }

    private Task<List<int>> AcikOturumlarAsync(int dersId, CancellationToken ct) =>
        db.Oturumlar.Where(o => o.DersId == dersId && o.Durum == OturumDurumu.Acik).Select(o => o.Id).ToListAsync(ct);

    // ---------------------------------------------------------------- Doğrulama

    /// <summary>Baştaki/sondaki boşlukları atar, aradaki boşlukları teke indirir (tekrar gönderim karşılaştırması için).</summary>
    public static string AdiDuzenle(string? ad) => BoslukRegex().Replace((ad ?? "").Trim(), " ");

    private static Hata? NoHatasi(string no) =>
        OgrenciNoKurali.GecerliMi(no) ? null : Hata.Gecersiz(OgrenciNoKurali.Aciklama);

    private static Hata? AdHatasi(string ad) =>
        ad.Length == 0 ? Hata.Gecersiz("Ad soyad boş olamaz.")
        : ad.Length > AdSoyadEnFazla ? Hata.Gecersiz($"Ad soyad en fazla {AdSoyadEnFazla} karakter olabilir.")
        : null;

    private static Hata? RizaHatasi(bool rizaVerildi, string? surum) =>
        !rizaVerildi ? null
        : string.IsNullOrWhiteSpace(surum) ? Hata.Gecersiz("Rıza verildiyse rıza metninin sürümü (rizaSurumu) gönderilmeli.")
        : surum.Trim().Length > RizaSurumuEnFazla ? Hata.Gecersiz($"Rıza sürümü en fazla {RizaSurumuEnFazla} karakter olabilir.")
        : null;

    private static Sonuc<OgrenciDto> OgrenciYok(string no) =>
        Hata.Bulunamadi(SorunKodlari.OgrenciBulunamadi, $"{no.Trim()} numaralı öğrenci bulunamadı.");

    [GeneratedRegex(@"\s+")]
    private static partial Regex BoslukRegex();
}
