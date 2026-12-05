namespace Yoklama.Ortak;

/// <summary>Yoklama oturumu.</summary>
/// <param name="Bitis">Oturum açıkken null.</param>
public sealed record OturumDto(
    int Id,
    int DersId,
    DateTime Baslangic,
    DateTime? Bitis,
    OturumDurumu Durum);

/// <summary>
/// Kameranın sayacı ve "son gelenler" listesi için oturumun güncel durumu (GET /api/oturumlar/{id}/gelenler).
/// Öğretmenin panelden yaptığı düzeltmeler (geri alma, elle geldi) burada görünür.
/// </summary>
/// <param name="Toplam">Derse kayıtlı öğrenci sayısı.</param>
/// <param name="Gelenler">Şu an "geldi" olan öğrenciler, en son gelen başta.</param>
public sealed record KameraOturumDurumuDto(
    int OturumId,
    OturumDurumu Durum,
    int Toplam,
    List<GelenOgrenciDto> Gelenler);

/// <summary>Oturuma gelmiş bir öğrenci.</summary>
public sealed record GelenOgrenciDto(
    string OgrenciNo,
    string AdSoyad,
    DateTime Zaman,
    YoklamaKaynagi Kaynak);

/// <summary>Kameranın göreceği açık oturum (GET /api/oturumlar/aktif).</summary>
public sealed record AktifOturumDto(
    int Id,
    int DersId,
    string DersKod,
    string DersAd,
    DateTime Baslangic);
