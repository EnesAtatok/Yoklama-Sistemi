// Bu model ileride Yoklama.Ortak projesine taşınacak.
using System;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Bir öğrencinin kayıt bilgileri ve KVKK açık rıza durumu.
    /// </summary>
    public class OgrenciKayitIstegi
    {
        public string OgrenciNo { get; set; }
        public string AdSoyad { get; set; }
        public bool RizaVerildi { get; set; }
        public DateTime RizaTarihi { get; set; }

        /// <summary>Öğrencinin onayladığı rıza metninin sürümü (bkz. RizaMetni.Surum).</summary>
        public string RizaSurumu { get; set; }
    }
}
