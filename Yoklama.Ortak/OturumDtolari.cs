namespace Yoklama.Ortak;

/// <summary>Yoklama oturumu.</summary>
/// <param name="Bitis">Oturum açıkken null.</param>
public sealed record OturumDto(
    int Id,
    int DersId,
    DateTime Baslangic,
    DateTime? Bitis,
    OturumDurumu Durum);

/// <summary>Kameranın göreceği açık oturum (GET /api/oturumlar/aktif).</summary>
public sealed record AktifOturumDto(
    int Id,
    int DersId,
    string DersKod,
    string DersAd,
    DateTime Baslangic);
