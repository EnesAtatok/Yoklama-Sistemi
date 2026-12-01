using System.Text.Json.Serialization;
using Yoklama.Ortak;

namespace Yoklama.Api.Dto;

/// <summary>Oturum başlatma.</summary>
public sealed class OturumBaslatIstegi
{
    [JsonRequired]
    public int DersId { get; set; }
}

/// <summary>Elle yoklama düzeltmesi. Kaynak her zaman "elle" olur.</summary>
public sealed class ElleYoklamaDuzeltmeIstegi
{
    /// <summary>true: geldi olarak işaretle. false: gelmedi olarak işaretle (kayıt silinmez).</summary>
    [JsonRequired]
    public bool Geldi { get; set; }

    /// <summary>Panelin gönderdiği alan; yok sayılır.</summary>
    public YoklamaKaynagi? Kaynak { get; set; }
}

/// <summary>Bir öğrencinin oturumdaki durumu.</summary>
/// <param name="Geldi">Kayıt yoksa ya da öğretmen "gelmedi" olarak düzelttiyse false.</param>
/// <param name="Zaman">Kaydın zamanı; kayıt yoksa null.</param>
/// <param name="Kaynak">Kaydın kaynağı; kayıt yoksa null.</param>
public sealed record OgrenciYoklamaSatiriDto(
    int OgrenciId,
    string OgrenciNo,
    string AdSoyad,
    DateTime? RizaTarihi,
    bool Geldi,
    DateTime? Zaman,
    YoklamaKaynagi? Kaynak,
    double? Mesafe,
    int? DuzeltenOgretmenId,
    DateTime? DuzeltmeZamani);

/// <summary>Oturumun geldi/gelmedi listesi ve özeti (GET /api/oturumlar/{id}/yoklama).</summary>
/// <param name="Ogrenciler">Derse kayıtlı tüm öğrenciler, öğrenci numarasına göre sıralı.</param>
/// <param name="KatilimYuzdesi">0-100, bir ondalık.</param>
public sealed record OturumYoklamaDto(
    OturumDto Oturum,
    DersDto Ders,
    List<OgrenciYoklamaSatiriDto> Ogrenciler,
    int ToplamOgrenci,
    int GelenSayisi,
    int ElleSayisi,
    int KameraSayisi,
    double KatilimYuzdesi);

/// <summary>
/// SignalR /hub/yoklama olay yükü. "YoklamaAlindi" (geldi=true) ve "YoklamaGeriAlindi" (geldi=false)
/// olayları bu biçimi taşır.
/// </summary>
public sealed record YoklamaAlindiOlayi(
    int Id,
    int OturumId,
    int OgrenciId,
    string OgrenciNo,
    string AdSoyad,
    DateTime Zaman,
    YoklamaKaynagi Kaynak,
    double? Mesafe,
    bool Geldi);

/// <summary>SignalR "OturumBitti" olay yükü: oturum kapandı. Panel canlı ekranı kapatır ya da salt okunur yapar.</summary>
/// <param name="Bitis">Oturumun kapandığı an (UTC).</param>
public sealed record OturumBittiOlayi(int OturumId, DateTime Bitis);

/// <summary><see cref="OturumListesiDegistiOlayi.Neden"/> değerleri.</summary>
public static class ListeDegisimNedeni
{
    public const string OgrenciSilindi = "ogrenci_silindi";
    public const string DerstenCikarildi = "dersten_cikarildi";
    public const string DerseEklendi = "derse_eklendi";

    public static readonly string[] Tumu = [OgrenciSilindi, DerstenCikarildi, DerseEklendi];
}

/// <summary>
/// SignalR "OturumListesiDegisti" olay yükü: açık oturumun öğrenci listesi değişti. Panel bu olayı alınca
/// GET /api/oturumlar/{oturumId}/yoklama ile listeyi yeniden çeker.
/// </summary>
/// <param name="Neden">"ogrenci_silindi" | "dersten_cikarildi" | "derse_eklendi"</param>
public sealed record OturumListesiDegistiOlayi(int OturumId, string Neden);
