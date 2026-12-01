using System.Collections.Generic;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrenci kayıtlarına erişim. YerelOgrenciServisi yalnızca bu bilgisayarda tutar;
    /// SunuculuOgrenciServisi buna ek olarak kayıt ve silmeyi sunucuya iletir.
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

        /// <summary>
        /// Öğrencinin kaydını (ad soyad ve rıza bilgisi) siler. Kayıt silindiyse true, zaten yoksa false döner.
        /// Yüz görüntülerini silmez; onlar OgrenciSilici'nin işidir.
        /// </summary>
        bool Sil(string ogrenciNo);
    }
}
