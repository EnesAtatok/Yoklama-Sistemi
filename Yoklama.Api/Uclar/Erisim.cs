using System.Security.Claims;
using Yoklama.Api.Guvenlik;
using Yoklama.Api.Veri;

namespace Yoklama.Api.Uclar;

/// <summary>
/// Sahiplik kuralı tek yerde: öğretmen yalnızca kendi derslerini (ve onların oturum/raporlarını) görür,
/// kamera bütün dersleri görür. Erişilemeyen kaynak "yok" sayılır ve 404 döner.
/// </summary>
internal static class Erisim
{
    public static IQueryable<Ders> ErisilebilirDersler(this YoklamaDbContext db, ClaimsPrincipal kullanici)
    {
        if (kullanici.OgretmenIdGetir() is int ogretmenId)
            return db.Dersler.Where(d => d.OgretmenId == ogretmenId);
        if (kullanici.CihazMi())
            return db.Dersler;
        return db.Dersler.Where(_ => false);
    }

    public static IQueryable<Oturum> ErisilebilirOturumlar(this YoklamaDbContext db, ClaimsPrincipal kullanici)
    {
        if (kullanici.OgretmenIdGetir() is int ogretmenId)
            return db.Oturumlar.Where(o => o.Ders.OgretmenId == ogretmenId);
        if (kullanici.CihazMi())
            return db.Oturumlar;
        return db.Oturumlar.Where(_ => false);
    }
}
