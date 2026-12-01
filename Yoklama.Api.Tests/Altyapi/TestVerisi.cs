using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Yoklama.Api.Veri;

namespace Yoklama.Api.Tests.Altyapi;

/// <summary>
/// Testlerin kendi küçük verisi (ornek-veri.json'a bağımlı değil; K4 o dosyayı değiştirse de testler bozulmaz).
///
///   Ayşe (Id 1) → TST101 (Id 1): Öğrenci 1 (rızalı), Öğrenci 2 (rızasız)
///   Burak (Id 2) → TST201 (Id 2): Öğrenci 3 (rızalı)
/// </summary>
public static class TestVerisi
{
    public const string Sifre = "Dogru-Sifre-123";

    public const string AyseEposta = "ayse@test.edu.tr";
    public const string BurakEposta = "burak@test.edu.tr";

    public const int AyseId = 1, BurakId = 2;
    public const int AyseDersId = 1, BurakDersId = 2;
    public const int RizaliOgrenciId = 1, RizasizOgrenciId = 2, BurakOgrencisiId = 3;

    public const string RizaliOgrenciNo = "9000000001";
    public const string RizasizOgrenciNo = "9000000002";
    public const string BurakOgrencisiNo = "9000000003";

    public static readonly DateTime RizaTarihi = new(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc);

    public static void Yukle(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<YoklamaDbContext>();
        var hasher = sp.GetRequiredService<IPasswordHasher<Ogretmen>>();

        var ayse = new Ogretmen { Id = AyseId, AdSoyad = "Ayşe Öğretmen", Eposta = AyseEposta };
        var burak = new Ogretmen { Id = BurakId, AdSoyad = "Burak Öğretmen", Eposta = BurakEposta };
        ayse.SifreHash = hasher.HashPassword(ayse, Sifre);
        burak.SifreHash = hasher.HashPassword(burak, Sifre);
        db.Ogretmenler.AddRange(ayse, burak);

        db.Dersler.AddRange(
            new Ders { Id = AyseDersId, Kod = "TST101", Ad = "Test Dersi A", OgretmenId = AyseId },
            new Ders { Id = BurakDersId, Kod = "TST201", Ad = "Test Dersi B", OgretmenId = BurakId });

        db.Ogrenciler.AddRange(
            new Ogrenci { Id = RizaliOgrenciId, OgrenciNo = RizaliOgrenciNo, AdSoyad = "Rızalı Öğrenci", RizaTarihi = RizaTarihi, RizaSurumu = "v1" },
            new Ogrenci { Id = RizasizOgrenciId, OgrenciNo = RizasizOgrenciNo, AdSoyad = "Rızasız Öğrenci" },
            new Ogrenci { Id = BurakOgrencisiId, OgrenciNo = BurakOgrencisiNo, AdSoyad = "Burak'ın Öğrencisi", RizaTarihi = RizaTarihi, RizaSurumu = "v1" });

        db.DersOgrencileri.AddRange(
            new DersOgrenci { DersId = AyseDersId, OgrenciId = RizaliOgrenciId },
            new DersOgrenci { DersId = AyseDersId, OgrenciId = RizasizOgrenciId },
            new DersOgrenci { DersId = BurakDersId, OgrenciId = BurakOgrencisiId });

        db.SaveChanges();
    }
}
