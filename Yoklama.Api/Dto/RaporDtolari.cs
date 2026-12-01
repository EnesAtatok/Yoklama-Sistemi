namespace Yoklama.Api.Dto;

/// <summary>
/// Dersin devam özeti (GET /api/raporlar/ders/{id}). Yalnızca kapalı oturumlar ve şu an derse kayıtlı öğrenciler sayılır.
/// Gelmedi olarak düzeltilmiş kayıt (geldi=false) devamsızlıktır.
/// </summary>
/// <param name="ToplamOturumSayisi">Dersin kapalı oturum sayısı.</param>
/// <param name="Ogrenciler">Öğrenci numarasına göre sıralı.</param>
public sealed record DersRaporOzetiDto(
    int DersId,
    string DersKod,
    string DersAd,
    int ToplamOturumSayisi,
    List<DersRaporOgrenciDto> Ogrenciler);

/// <param name="DevamsizlikSayisi">ToplamOturumSayisi - KatildigiOturumSayisi.</param>
/// <param name="KatilimYuzdesi">0-100, bir ondalık. Kapalı oturum yoksa 0.</param>
public sealed record DersRaporOgrenciDto(
    int OgrenciId,
    string OgrenciNo,
    string AdSoyad,
    int KatildigiOturumSayisi,
    int DevamsizlikSayisi,
    double KatilimYuzdesi);
