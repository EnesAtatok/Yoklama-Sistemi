namespace Yoklama.Ortak;

/// <summary>
/// Geliştirme sunucusunun varsayılan adresi (kamera, öğretmen programı ve başlatıcı aynı yeri kullanır).
/// macOS'ta 5000 portunu AirPlay Alıcısı tutar ve oraya giden istek sunucumuza değil ona gider;
/// bu yüzden Mac'te 5080 kullanılır. Ayar dosyasında "adres" yazılıysa o geçerlidir.
/// </summary>
public static class VarsayilanSunucu
{
    public static int Port => OperatingSystem.IsMacOS() ? 5080 : 5000;

    public static string Adres => "http://localhost:" + Port;
}
