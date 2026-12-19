namespace Yoklama.Api.Dto;

/// <summary>Müdür panelindeki öğretmen (müdür hesapları listelenmez).</summary>
public sealed record MudurOgretmenDto(int Id, string AdSoyad, string Eposta);

/// <summary>Müdür panelindeki ders: kimin verdiği, kaç öğrencisi olduğu ve açık oturumu olup olmadığı.</summary>
public sealed record MudurDersDto(
    int Id,
    string Kod,
    string Ad,
    int OgretmenId,
    string OgretmenAdSoyad,
    int OgrenciSayisi,
    bool AcikOturumVar);

/// <summary>Dersi bir öğretmene atama. Her dersin tek öğretmeni vardır; ders önceki öğretmenden alınır.</summary>
public sealed class DersAtamaIstegi
{
    public int OgretmenId { get; set; }
}

/// <summary>Yeni ders.</summary>
public sealed class DersOlusturIstegi
{
    /// <summary>Ders kodu (ör. BLM401). Büyük harfe çevrilir, benzersiz olmalı, en çok 20 karakter.</summary>
    public string Kod { get; set; } = "";
    /// <summary>Ders adı, en çok 200 karakter.</summary>
    public string Ad { get; set; } = "";
    /// <summary>Dersi verecek öğretmen.</summary>
    public int OgretmenId { get; set; }
}
