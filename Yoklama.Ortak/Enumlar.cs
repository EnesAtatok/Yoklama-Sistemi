namespace Yoklama.Ortak;

/// <summary>Yoklama oturumunun durumu. JSON'da "acik" / "kapali" olarak taşınır.</summary>
public enum OturumDurumu
{
    Acik,
    Kapali
}

/// <summary>Yoklama kaydının kaynağı. JSON'da "kamera" / "elle" olarak taşınır.</summary>
public enum YoklamaKaynagi
{
    Kamera,
    Elle
}
