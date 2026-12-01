using Yoklama.Api.Veri;
using Yoklama.Ortak;

namespace Yoklama.Api.Dto;

internal static class Eslemeler
{
    public static OgretmenDto Dto(this Ogretmen o) => new(o.Id, o.AdSoyad, o.Eposta);
    public static DersDto Dto(this Ders d) => new(d.Id, d.Kod, d.Ad, d.OgretmenId);
    public static OgrenciDto Dto(this Ogrenci o) => new(o.Id, o.OgrenciNo, o.AdSoyad, o.RizaTarihi, o.RizaSurumu);
    public static OturumDto Dto(this Oturum o) => new(o.Id, o.DersId, o.Baslangic, o.Bitis, o.Durum);

    /// <summary>Öğrenci bilgisi için <paramref name="ogrenci"/> verilmeli (kayıttaki gezinme özelliği yüklenmemiş olabilir).</summary>
    public static YoklamaKaydiDto Dto(this YoklamaKaydi y, Ogrenci ogrenci) => new(
        y.Id, y.OturumId, y.OgrenciId, ogrenci.OgrenciNo, ogrenci.AdSoyad,
        y.Zaman, y.Kaynak, y.Mesafe, y.Geldi, y.DuzeltenOgretmenId, y.DuzeltmeZamani);

    public static YoklamaAlindiOlayi Olay(this YoklamaKaydiDto y) => new(
        y.Id, y.OturumId, y.OgrenciId, y.OgrenciNo, y.AdSoyad, y.Zaman, y.Kaynak, y.Mesafe, y.Geldi);
}
