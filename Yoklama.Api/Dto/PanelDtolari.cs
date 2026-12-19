namespace Yoklama.Api.Dto;

// Sınıf adları Swagger şema adı olur ve K3'ün swagger-types.d.ts dosyasındaki adlarla aynıdır. Değiştirmeyin.

/// <summary>Öğretmen girişi.</summary>
public sealed class GirisIstegi
{
    /// <summary>E-posta (büyük/küçük harf fark etmez).</summary>
    public string Eposta { get; set; } = "";
    public string Sifre { get; set; } = "";
}

/// <summary>Başarılı giriş yanıtı.</summary>
/// <param name="Token">JWT. Panel uçlarında "Authorization: Bearer {token}", hub'da access_token sorgu parametresi.</param>
/// <param name="SonGecerlilik">Token'ın geçerliliğinin bittiği an (UTC).</param>
/// <param name="Ogretmen">Giriş yapan kullanıcı (öğretmen ya da müdür).</param>
/// <param name="Rol">"ogretmen" ya da "mudur". Müdür, /api/mudur uçlarını kullanır; kendisine ders atanmaz.</param>
public sealed record GirisYaniti(string Token, DateTime SonGecerlilik, OgretmenDto Ogretmen, string Rol);

public sealed record OgretmenDto(int Id, string AdSoyad, string Eposta);

public sealed record DersDto(int Id, string Kod, string Ad, int OgretmenId);

/// <summary>Öğrenciyi derse ekleme (panel).</summary>
public sealed class DersOgrenciEkleIstegi
{
    /// <summary>Daha önce kamerada kaydedilmiş öğrencinin numarası.</summary>
    public string OgrenciNo { get; set; } = "";
}
