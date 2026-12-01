using System.Text.Json.Serialization;

namespace Yoklama.Ortak;

/// <summary>
/// Kameranın yeni öğrenci kaydı (POST /api/ogrenciler). K4'ün WindowsFormsApp56.OgrenciKayitIstegi sınıfının yerini alır.
/// Tekrar gönderilebilir: aynı numara ve aynı ad soyad ile gelirse mevcut kayıt 200 ile döner.
/// </summary>
public sealed class OgrenciKayitIstegi
{
    /// <summary>Öğrenci numarası (bkz. <see cref="OgrenciNoKurali"/>).</summary>
    public string OgrenciNo { get; set; } = "";

    public string AdSoyad { get; set; } = "";

    /// <summary>Öğrenci KVKK açık rıza metnini onayladı mı. Rıza tarihi sunucu saatinden yazılır.</summary>
    [JsonRequired]
    public bool RizaVerildi { get; set; }

    /// <summary>Onaylanan rıza metninin sürümü (K4: RizaMetni.Surum). <see cref="RizaVerildi"/> true ise zorunlu.</summary>
    public string? RizaSurumu { get; set; }
}

/// <summary>
/// Öğrencinin adını ve rıza durumunu günceller (PUT /api/ogrenciler/{ogrenciNo}). Tüm alanlar gönderilir.
/// Rıza ilk kez verildiğinde ya da sürüm değiştiğinde rıza tarihi sunucu saatinden yazılır;
/// rıza geri alınınca rıza tarihi ve sürümü boşalır.
/// </summary>
public sealed class OgrenciGuncellemeIstegi
{
    public string AdSoyad { get; set; } = "";

    [JsonRequired]
    public bool RizaVerildi { get; set; }

    /// <summary><see cref="RizaVerildi"/> true ise zorunlu.</summary>
    public string? RizaSurumu { get; set; }
}
