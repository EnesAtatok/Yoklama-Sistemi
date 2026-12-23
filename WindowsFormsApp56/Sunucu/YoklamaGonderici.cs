using System;
using System.Collections.Generic;
using Yoklama.Ortak;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Tanınan öğrencileri seçili oturum için gönderim kuyruğuna (<see cref="GidenKutusu"/>) ekler.
    /// - Bir öğrenci <see cref="GerekliKareSayisi"/> kare üst üste tanınınca kuyruğa girer (tek karelik yanlış tanıma gitmesin).
    /// - Her öğrenci bir oturum için bir kez kuyruğa girer; sunucu tekrar gönderimi zaten 200 ile karşılar.
    /// - Sonradan düzelebilecek bir nedenle reddedilen öğrenci (derse kayıtlı değil, rıza yok...) hâlâ kameradaysa
    ///   <see cref="RetSonrasiBekleme"/> sonra yeniden denenir.
    /// Bütün metotlar arayüz iş parçacığından çağrılmalı (kilit yok).
    /// </summary>
    public class YoklamaGonderici
    {
        /// <summary>Kuyruğa girmek için gereken art arda tanıma sayısı.</summary>
        public int GerekliKareSayisi { get; set; } = 5;

        /// <summary>Bu süre görülmeyen öğrencinin sayacı sıfırlanır.</summary>
        public TimeSpan SeriZamanAsimi { get; set; } = TimeSpan.FromSeconds(1.5);

        /// <summary>Reddedilen öğrencinin yeniden gönderilmesi için en az bekleme (her karede tekrar denenmesin).</summary>
        public TimeSpan RetSonrasiBekleme { get; set; } = TimeSpan.FromSeconds(30);

        private readonly GidenKutusu _kutu;
        private readonly Dictionary<string, (int sayi, DateTimeOffset son, double enIyiMesafe)> _seriler =
            new Dictionary<string, (int, DateTimeOffset, double)>();
        /// <summary>Kuyruğa girmiş (oturumId, öğrenci no) çiftleri.</summary>
        private readonly HashSet<(int, string)> _islenen = new HashSet<(int, string)>();
        /// <summary>Reddedilenler: bu andan önce yeniden kuyruğa girmez.</summary>
        private readonly Dictionary<(int, string), DateTimeOffset> _bekleyenler = new Dictionary<(int, string), DateTimeOffset>();

        public YoklamaGonderici(GidenKutusu kutu)
        {
            _kutu = kutu ?? throw new ArgumentNullException(nameof(kutu));
            // Önceki çalışmadan kuyrukta kalanlar tekrar eklenmesin
            foreach (var i in kutu.Isler)
                if (i.Tur == IsTuru.Yoklama) _islenen.Add((i.Yoklama.OturumId, i.Yoklama.OgrenciNo));
        }

        /// <summary>Gönderilecek oturum. null ise tanımalar yok sayılır.</summary>
        public int? OturumId { get; private set; }

        public void OturumSec(int? oturumId)
        {
            if (OturumId == oturumId) return;
            OturumId = oturumId;
            _seriler.Clear(); // başka oturumda başlamış seri yeni oturuma sayılmasın
        }

        /// <summary>Öğrenci silinince çağrılır: aynı oturumda yeniden kaydedilirse tekrar gönderilebilsin.</summary>
        public void OgrenciUnut(string ogrenciNo)
        {
            _islenen.RemoveWhere(x => x.Item2 == ogrenciNo);
            _seriler.Remove(ogrenciNo);
            foreach (var anahtar in new List<(int, string)>(_bekleyenler.Keys))
                if (anahtar.Item2 == ogrenciNo) _bekleyenler.Remove(anahtar);
        }

        /// <summary>
        /// Öğretmen öğrenciyi panelden "gelmedi" yapınca çağrılır: kamera onu yeniden tanırsa tekrar gönderilsin.
        /// Kuyrukta hâlâ gönderilmeyi bekleyen işi varsa dokunulmaz (sunucu henüz görmedi).
        /// </summary>
        public void OturumdanUnut(int oturumId, string ogrenciNo)
        {
            foreach (var i in _kutu.Isler)
                if (i.Tur == IsTuru.Yoklama && i.Yoklama.OturumId == oturumId && i.OgrenciNo == ogrenciNo) return;
            _islenen.Remove((oturumId, ogrenciNo));
            _seriler.Remove(ogrenciNo);
        }

        /// <summary>
        /// Sunucu yoklamayı reddedince çağrılır. Neden bu arada düzelebilecek türdense (öğretmen öğrenciyi derse ekler,
        /// rıza verilir...) öğrenci aynı oturumda yeniden gönderilebilir. Diğer retler (zaman, oturum kapalı) kesindir.
        /// </summary>
        public void Reddedildi(int oturumId, string ogrenciNo, string kod, DateTimeOffset simdi)
        {
            if (kod != "DERSE_KAYITLI_DEGIL" && kod != "RIZA_YOK" && kod != "OGRENCI_BULUNAMADI") return;
            _islenen.Remove((oturumId, ogrenciNo));
            _bekleyenler[(oturumId, ogrenciNo)] = simdi + RetSonrasiBekleme;
        }

        /// <summary>Bir karede tanınan öğrenciyi bildirir. Kuyruğa yeni girdiyse true.</summary>
        public bool Tanindi(string ogrenciNo, double mesafe, DateTimeOffset zaman)
        {
            if (OturumId == null || !OgrenciNoKurali.GecerliMi(ogrenciNo)) return false;
            int oturum = OturumId.Value;
            if (_islenen.Contains((oturum, ogrenciNo))) return false;
            if (_kutu.NumaraCakisiyor(ogrenciNo)) return false; // sunucuda bu numara başka birinin
            if (_bekleyenler.TryGetValue((oturum, ogrenciNo), out var enErken))
            {
                if (zaman < enErken) return false;
                _bekleyenler.Remove((oturum, ogrenciNo));
            }

            if (_seriler.TryGetValue(ogrenciNo, out var seri) && zaman - seri.son <= SeriZamanAsimi)
                seri = (seri.sayi + 1, zaman, Math.Min(seri.enIyiMesafe, mesafe));
            else
                seri = (1, zaman, mesafe);

            if (seri.sayi < GerekliKareSayisi)
            {
                _seriler[ogrenciNo] = seri;
                return false;
            }

            _seriler.Remove(ogrenciNo);
            _islenen.Add((oturum, ogrenciNo));
            _kutu.Ekle(new BekleyenIs
            {
                Tur = IsTuru.Yoklama,
                OgrenciNo = ogrenciNo,
                Yoklama = new YoklamaGonderIstegi
                {
                    OturumId = oturum,
                    OgrenciNo = ogrenciNo,
                    Zaman = zaman, // gerçek tanıma anı: kuyrukta beklese de doğru saat yazılır
                    // serideki en iyi (en küçük) uzaklık; sunucu ≥ 0 bekler
                    Mesafe = double.IsNaN(seri.enIyiMesafe) ? (double?)null : Math.Round(Math.Max(0, seri.enIyiMesafe), 1)
                }
            });
            return true;
        }
    }
}
