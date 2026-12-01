using System.Text.Json.Serialization;

namespace Yoklama.Ortak;

/// <summary>
/// Kameranın tanıdığı öğrenciyi bildirmesi (POST /api/yoklama).
/// Aynı istek tekrar gönderilebilir (çevrimdışı kuyruk): ikinci gönderimde mevcut kayıt döner.
/// </summary>
public sealed class YoklamaGonderIstegi
{
    /// <summary>Oturum. Çevrimdışı kuyrukta, kaydın alındığı oturumun kimliği saklanmalı.</summary>
    [JsonRequired]
    public int OturumId { get; set; }

    /// <summary>Tanınan öğrencinin numarası (bkz. <see cref="OgrenciNoKurali"/>).</summary>
    public string OgrenciNo { get; set; } = "";

    /// <summary>Tanıma anı. Boşsa sunucu saati. Çevrimdışı kuyrukta gerçek tanıma anı gönderilmeli.</summary>
    public DateTimeOffset? Zaman { get; set; }

    /// <summary>Tanıma modelinin uzaklık değeri (LBPH: küçük = daha emin).</summary>
    public double? Mesafe { get; set; }
}

/// <summary>Tek bir yoklama kaydı.</summary>
/// <param name="Geldi">false: öğretmen kaydı "gelmedi" olarak düzeltti (kayıt silinmez).</param>
/// <param name="Mesafe">Kamera kaydında tanıma uzaklığı. Elle oluşturulan kayıtta null.</param>
/// <param name="DuzeltenOgretmenId">Son elle düzeltmeyi yapan öğretmen; düzeltme yoksa null.</param>
/// <param name="DuzeltmeZamani">Son elle düzeltmenin zamanı; düzeltme yoksa null.</param>
public sealed record YoklamaKaydiDto(
    int Id,
    int OturumId,
    int OgrenciId,
    string OgrenciNo,
    string AdSoyad,
    DateTime Zaman,
    YoklamaKaynagi Kaynak,
    double? Mesafe,
    bool Geldi,
    int? DuzeltenOgretmenId,
    DateTime? DuzeltmeZamani);
