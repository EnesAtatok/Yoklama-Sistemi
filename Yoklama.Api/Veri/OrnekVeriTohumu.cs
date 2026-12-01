using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Yoklama.Ortak;

namespace Yoklama.Api.Veri;

/// <summary>
/// Geliştirme ortamında, veritabanı boşsa K4'ün docs/test-verisi/ornek-veri.json dosyasını yerinden okuyup yükler.
/// Dosyadaki "+03:00" tarihleri UTC'ye çevrilir. Dosyadaki SifreHash ("ORNEK-HASH") kullanılmaz:
/// her öğretmenin şifresi Tohum:GelistirmeSifresi ayarından hash'lenir.
/// </summary>
internal static class OrnekVeriTohumu
{
    private static readonly JsonSerializerOptions JsonAyari = new() { PropertyNameCaseInsensitive = true };

    public static async Task<bool> YukleAsync(
        YoklamaDbContext db,
        string dosyaYolu,
        string gelistirmeSifresi,
        IPasswordHasher<Ogretmen> hasher,
        ILogger logger,
        CancellationToken ct = default)
    {
        if (await db.Ogretmenler.AnyAsync(ct))
        {
            logger.LogInformation("Veritabanı boş değil, örnek veri yüklenmedi.");
            return false;
        }
        if (!File.Exists(dosyaYolu))
        {
            logger.LogWarning("Örnek veri dosyası bulunamadı, tohumlama atlandı: {Yol}", dosyaYolu);
            return false;
        }

        OrnekVeri veri;
        await using (var akis = File.OpenRead(dosyaYolu))
        {
            veri = await JsonSerializer.DeserializeAsync<OrnekVeri>(akis, JsonAyari, ct)
                   ?? throw new InvalidOperationException("Örnek veri dosyası boş: " + dosyaYolu);
        }

        await using var islem = await db.Database.BeginTransactionAsync(ct);

        foreach (var o in veri.Ogretmen)
        {
            var ogretmen = new Ogretmen { Id = o.Id, AdSoyad = o.AdSoyad, Eposta = o.Eposta.Trim().ToLowerInvariant() };
            ogretmen.SifreHash = hasher.HashPassword(ogretmen, gelistirmeSifresi);
            db.Ogretmenler.Add(ogretmen);
        }
        db.Dersler.AddRange(veri.Ders.Select(d => new Ders { Id = d.Id, Kod = d.Kod, Ad = d.Ad, OgretmenId = d.OgretmenId }));
        db.Ogrenciler.AddRange(veri.Ogrenci.Select(o => new Ogrenci
        {
            Id = o.Id,
            OgrenciNo = o.OgrenciNo,
            AdSoyad = o.AdSoyad,
            RizaTarihi = o.RizaTarihi?.UtcDateTime,
            RizaSurumu = null // örnek veride sürüm bilgisi yok
        }));
        db.DersOgrencileri.AddRange(veri.DersOgrenci.Select(x => new DersOgrenci { DersId = x.DersId, OgrenciId = x.OgrenciId }));
        db.Oturumlar.AddRange(veri.Oturum.Select(o => new Oturum
        {
            Id = o.Id,
            DersId = o.DersId,
            Baslangic = o.Baslangic.UtcDateTime,
            Bitis = o.Bitis?.UtcDateTime,
            Durum = o.Durum == "acik" ? OturumDurumu.Acik : OturumDurumu.Kapali
        }));
        db.Yoklamalar.AddRange(veri.Yoklama.Select(y => new YoklamaKaydi
        {
            Id = y.Id,
            OturumId = y.OturumId,
            OgrenciId = y.OgrenciId,
            Zaman = y.Zaman.UtcDateTime,
            Kaynak = y.Kaynak == "elle" ? YoklamaKaynagi.Elle : YoklamaKaynagi.Kamera,
            Mesafe = y.Mesafe,
            Geldi = true
        }));

        await db.SaveChangesAsync(ct);
        await islem.CommitAsync(ct);

        logger.LogInformation(
            "Örnek veri yüklendi: {Ogretmen} öğretmen, {Ders} ders, {Ogrenci} öğrenci, {DersOgrenci} ders kaydı, {Oturum} oturum, {Yoklama} yoklama.",
            veri.Ogretmen.Count, veri.Ders.Count, veri.Ogrenci.Count, veri.DersOgrenci.Count, veri.Oturum.Count, veri.Yoklama.Count);
        return true;
    }

    // ornek-veri.json'daki alan adları (PascalCase). Fazla alanlar (ör. SifreHash) yok sayılır.
    private sealed record OrnekVeri(
        List<OrnekOgretmen> Ogretmen,
        List<OrnekDers> Ders,
        List<OrnekOgrenci> Ogrenci,
        List<OrnekDersOgrenci> DersOgrenci,
        List<OrnekOturum> Oturum,
        List<OrnekYoklama> Yoklama);

    private sealed record OrnekOgretmen(int Id, string AdSoyad, string Eposta);
    private sealed record OrnekDers(int Id, string Kod, string Ad, int OgretmenId);
    private sealed record OrnekOgrenci(int Id, string OgrenciNo, string AdSoyad, DateTimeOffset? RizaTarihi);
    private sealed record OrnekDersOgrenci(int DersId, int OgrenciId);
    private sealed record OrnekOturum(int Id, int DersId, DateTimeOffset Baslangic, DateTimeOffset? Bitis, string Durum);
    private sealed record OrnekYoklama(int Id, int OturumId, int OgrenciId, DateTimeOffset Zaman, string Kaynak, double? Mesafe);
}
