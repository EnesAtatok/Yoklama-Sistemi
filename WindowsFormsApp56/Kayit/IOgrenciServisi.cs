using System.Collections.Generic;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrenci kayıtlarına erişim.
    /// Aşama 2'de yerine POST /api/ogrenciler çağıran bir servis gelecek.
    /// </summary>
    public interface IOgrenciServisi
    {
        /// <summary>Bu numarayla kayıtlı öğrenci varsa true döner.</summary>
        bool Var(string ogrenciNo);

        /// <summary>Yeni öğrenciyi kaydeder.</summary>
        void Kaydet(OgrenciKayitIstegi istek);

        /// <summary>Kayıtlı bütün öğrencileri döndürür.</summary>
        IReadOnlyList<OgrenciKayitIstegi> Listele();

        /// <summary>Öğrencinin adını soyadını döndürür; öğrenci yoksa null döner.</summary>
        string AdSoyadGetir(string ogrenciNo);
    }
}
