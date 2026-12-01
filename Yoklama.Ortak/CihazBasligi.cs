namespace Yoklama.Ortak;

/// <summary>Kamera uçlarının istediği kimlik başlığı.</summary>
public static class CihazBasligi
{
    /// <summary>HTTP başlık adı. Değeri, sunucuda tanımlı cihaz anahtarlarından biri olmalı.</summary>
    public const string Ad = "X-Cihaz-Anahtari";
}
