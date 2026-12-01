namespace Yoklama.Ortak;

/// <summary>
/// Öğrenci numarası kuralı. Uzunluk yalnızca burada tanımlıdır; API, kamera ve testler bu sabiti kullanır.
/// Ekipte farklı uzunlukta numara çıkarsa yalnızca <see cref="Uzunluk"/> değiştirilir.
/// </summary>
public static class OgrenciNoKurali
{
    /// <summary>Öğrenci numarasındaki rakam sayısı.</summary>
    public const int Uzunluk = 10;

    /// <summary>Kullanıcıya gösterilecek kural açıklaması.</summary>
    public static string Aciklama => $"Öğrenci numarası {Uzunluk} haneli olmalı ve yalnızca rakam içermeli.";

    /// <summary>Numara tam <see cref="Uzunluk"/> haneli ve yalnızca ASCII rakamlardan oluşuyorsa true döner.</summary>
    public static bool GecerliMi(string? ogrenciNo)
    {
        if (ogrenciNo is null || ogrenciNo.Length != Uzunluk) return false;
        foreach (char c in ogrenciNo)
        {
            if (c < '0' || c > '9') return false;
        }
        return true;
    }
}
