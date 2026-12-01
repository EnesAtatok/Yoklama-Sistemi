namespace Yoklama.Ortak;

/// <summary>Öğrenci bilgisi ve KVKK açık rıza durumu.</summary>
/// <param name="Id">Veritabanı kimliği.</param>
/// <param name="OgrenciNo">Öğrenci numarası (bkz. <see cref="OgrenciNoKurali"/>).</param>
/// <param name="AdSoyad">Ad soyad.</param>
/// <param name="RizaTarihi">Açık rıza tarihi (UTC, ISO 8601). Rıza vermeyen öğrencide null.</param>
/// <param name="RizaSurumu">Onaylanan rıza metninin sürümü (ör. "v1"). Bilinmiyorsa null.</param>
public sealed record OgrenciDto(
    int Id,
    string OgrenciNo,
    string AdSoyad,
    DateTime? RizaTarihi,
    string? RizaSurumu);
