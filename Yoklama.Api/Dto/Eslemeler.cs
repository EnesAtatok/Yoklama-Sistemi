using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Dto;

internal static class Eslemeler
{
    public static OgretmenDto Dto(this Ogretmen o) => new(o.Id, o.AdSoyad, o.Eposta);
    public static DersDto Dto(this Ders d) => new(d.Id, d.Kod, d.Ad, d.OgretmenId);
    public static OgrenciDto Dto(this Ogrenci o) => new(o.Id, o.OgrenciNo, o.AdSoyad, o.RizaTarihi, o.RizaSurumu);
}
