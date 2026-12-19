using Yoklama.Ortak;

namespace Yoklama.Api.Veri;

// Tablo adları taslak şemadaki gibi tekildir (bkz. YoklamaDbContext). Tüm DateTime alanları UTC'dir.

public class Ogretmen
{
    public int Id { get; set; }
    public string AdSoyad { get; set; } = "";
    /// <summary>Küçük harfe çevrilmiş olarak saklanır.</summary>
    public string Eposta { get; set; } = "";
    /// <summary>ASP.NET Core PasswordHasher çıktısı.</summary>
    public string SifreHash { get; set; } = "";
    /// <summary><see cref="Roller.Ogretmen"/> ya da <see cref="Roller.Mudur"/>. Müdüre ders atanmaz.</summary>
    public string Rol { get; set; } = Roller.Ogretmen;

    public List<Ders> Dersler { get; set; } = [];
}

/// <summary>Kullanıcı (Ogretmen tablosu) rolleri; veritabanında ve JWT "rol" talebinde bu değerler durur.</summary>
public static class Roller
{
    public const string Ogretmen = "ogretmen";
    /// <summary>Öğretmenleri ve dersleri yönetir: ders oluşturur, dersi öğretmene atar.</summary>
    public const string Mudur = "mudur";
}

public class Ders
{
    public int Id { get; set; }
    public string Kod { get; set; } = "";
    public string Ad { get; set; } = "";
    public int OgretmenId { get; set; }
    public Ogretmen Ogretmen { get; set; } = null!;

    public List<DersOgrenci> Ogrenciler { get; set; } = [];
    public List<Oturum> Oturumlar { get; set; } = [];
}

public class Ogrenci
{
    public int Id { get; set; }
    public string OgrenciNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    /// <summary>KVKK açık rıza tarihi. Rıza yoksa null; kamera kaydı kabul edilmez.</summary>
    public DateTime? RizaTarihi { get; set; }
    /// <summary>Onaylanan rıza metninin sürümü (K4: RizaMetni.Surum).</summary>
    public string? RizaSurumu { get; set; }

    public List<DersOgrenci> Dersler { get; set; } = [];
    public List<YoklamaKaydi> Yoklamalar { get; set; } = [];
}

public class DersOgrenci
{
    public int DersId { get; set; }
    public Ders Ders { get; set; } = null!;
    public int OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;
}

public class Oturum
{
    public int Id { get; set; }
    public int DersId { get; set; }
    public Ders Ders { get; set; } = null!;
    public DateTime Baslangic { get; set; }
    public DateTime? Bitis { get; set; }
    public OturumDurumu Durum { get; set; }

    public List<YoklamaKaydi> Yoklamalar { get; set; } = [];
}

/// <summary>"Yoklama" tablosu. Sınıf adı, kök ad alanı "Yoklama" ile çakışmasın diye farklı.</summary>
public class YoklamaKaydi
{
    public int Id { get; set; }
    public int OturumId { get; set; }
    public Oturum Oturum { get; set; } = null!;
    public int OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;
    public DateTime Zaman { get; set; }
    public YoklamaKaynagi Kaynak { get; set; }
    /// <summary>Tanıma modelinin uzaklık değeri. Elle oluşturulan kayıtta null; elle düzeltmede ilk değer korunur.</summary>
    public double? Mesafe { get; set; }
    /// <summary>false: öğretmen kaydı "gelmedi" olarak düzeltti. Kayıt silinmez.</summary>
    public bool Geldi { get; set; } = true;
    public int? DuzeltenOgretmenId { get; set; }
    public Ogretmen? DuzeltenOgretmen { get; set; }
    public DateTime? DuzeltmeZamani { get; set; }
}
