using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using Yoklama.Arayuz;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrenci kayıt ekranı: numara, ad soyad ve KVKK rızasını alır, kamera önizlemesini gösterir,
    /// onaydan sonra yüz karelerini yakalar. Kayıt tamamlanırsa true ile kapanır.
    /// </summary>
    public class OgrenciKayitPenceresi : Window
    {
        /// <summary>Bir öğrenci için yakalanacak yüz karesi sayısı.</summary>
        public const int HedefKareSayisi = 15;

        /// <summary>Kaydedilecek yüz kutusunun en küçük genişliği ve yüksekliği (piksel).</summary>
        public const int MinYuzBoyutu = 120;

        /// <summary>İki kayıt arasında beklenecek en kısa süre (ms).</summary>
        public const int KareAraligiMs = 300;

        /// <summary>Laplacian varyansı bunun altındaysa kare bulanık sayılır.</summary>
        public const double BulaniklikEsigi = 60.0;

        private readonly KameraGoruntusu onizleme = new KameraGoruntusu
        {
            Width = 640,
            Height = 480,
            BosBaslik = "Kamera açılıyor...",
            BosAlt = ""
        };
        private readonly TextBox txtOgrenciNo = new TextBox { MaxLength = Yoklama.Ortak.OgrenciNoKurali.Uzunluk, Watermark = "ör. 1231602057" };
        private readonly TextBox txtAdSoyad = new TextBox { Watermark = "Ad Soyad" };
        private readonly TextBox txtRiza = new TextBox
        {
            Text = RizaMetni.Metin,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            Height = 190,
            FontSize = Tema.YaziKucuk,
            VerticalContentAlignment = VerticalAlignment.Top
        };
        private readonly CheckBox chkRiza = new CheckBox { Content = "Okudum, onaylıyorum" };
        private readonly Button btnBaslat = new Button { Content = "Kaydı Başlat", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 38, IsEnabled = false };
        private readonly Button btnIptal = new Button { Content = "İptal", HorizontalAlignment = HorizontalAlignment.Stretch, IsCancel = true };
        private readonly ProgressBar ilerleme = new ProgressBar { Minimum = 0, Maximum = HedefKareSayisi, Height = 10, Margin = new Thickness(0, 4, 0, 0) };
        private readonly TextBlock lblDurum = new TextBlock { TextWrapping = TextWrapping.Wrap, MinHeight = 38 };
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        private readonly DersSecimPaneli dersPaneli = new DersSecimPaneli { Baslik = "Gireceği dersler", Width = 240 };

        private readonly BusinessRecognition _tanima;
        private readonly IOgrenciServisi _servis;
        private VideoCapture _capture;

        // Yakalama durumu
        private readonly List<string> _kaydedilenler = new List<string>(); // bu oturumda yazılan png yolları
        private readonly Stopwatch _sonKayitSayaci = new Stopwatch();
        private bool _yakalaniyor;
        private bool _tamamlandi;
        private string _ogrenciNo;
        private string _adSoyad;

        public OgrenciKayitPenceresi(BusinessRecognition tanima, IOgrenciServisi servis)
        {
            _tanima = tanima ?? throw new ArgumentNullException(nameof(tanima));
            _servis = servis ?? throw new ArgumentNullException(nameof(servis));

            ArayuzuKur();
            Opened += async (s, e) =>
            {
                await KamerayiAcAsync();
                await dersPaneli.BaslatAsync(_servis, null);
            };
            Closing += (s, e) => Kapaniyor();
            timer.Tick += Timer_Tick;
        }

        private void ArayuzuKur()
        {
            Title = "Öğrenci Kaydı";
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            txtOgrenciNo.TextChanged += (s, e) => Dogrula();
            txtAdSoyad.TextChanged += (s, e) => Dogrula();
            chkRiza.IsCheckedChanged += (s, e) => Dogrula();
            btnBaslat.Click += async (s, e) => await BaslatAsync();
            btnIptal.Click += (s, e) => Close(false);
            Tema.BirincilYap(btnBaslat);

            var form = new StackPanel
            {
                Width = 290,
                Margin = new Thickness(16, 0),
                Spacing = 4,
                Children =
                {
                    Tema.Etiket("Öğrenci No"), txtOgrenciNo,
                    Bosluk(6), Tema.Etiket("Ad Soyad"), txtAdSoyad,
                    Bosluk(6), txtRiza,
                    Tema.Aciklama("Sürüm: " + RizaMetni.Surum),
                    chkRiza,
                    Bosluk(4), btnBaslat, btnIptal,
                    Bosluk(4), ilerleme, lblDurum
                }
            };

            Content = new StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                Margin = new Thickness(16),
                Children = { onizleme, form, dersPaneli }
            };
            dersPaneli.Height = 480;
        }

        private static Control Bosluk(double yukseklik) => new Border { Height = yukseklik };

        private async Task KamerayiAcAsync()
        {
            Cursor = new Cursor(StandardCursorType.Wait);
            try
            {
                _capture = Kamera.Ac();
            }
            finally
            {
                Cursor = Cursor.Default;
            }

            Dogrula();
            if (_capture == null)
            {
                onizleme.BosBaslik = "Kamera açılamadı";
                onizleme.InvalidateVisual();
                await Mesaj.Goster(this, Kamera.AcilamadiMesaji, "Kamera", MesajTuru.Uyari);
                return;
            }
            timer.Start();
            onizleme.Canli = true;
        }

        private void KamerayiKapat()
        {
            timer.Stop();
            _capture?.Dispose();
            _capture = null;
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_capture == null) return;

            bool hedefeUlasildi = false;
            try
            {
                using (var frame = _capture.QueryFrame())
                {
                    if (frame == null || frame.IsEmpty) return;

                    var yuzler = _tanima.DetectFaces(frame);

                    // Yüz, çerçeve çizilmeden ÖNCE temiz kareden kesilip kaydedilir; bu sıra değişmemeli.
                    if (_yakalaniyor)
                        hedefeUlasildi = KareyiIsle(frame, yuzler);

                    CerceveCiz(frame, yuzler);
                    onizleme.GoruntuAyarla(frame, null);
                }
            }
            catch (Exception ex)
            {
                bool yarimKaldi = _yakalaniyor;
                KamerayiKapat();
                if (yarimKaldi) YarimKaydiGeriAl();
                YakalamaModu(false); // alanları açar, ilerlemeyi sıfırlar, Dogrula çağırır

                _ = Mesaj.Goster(this,
                    "Görüntü işlenirken hata: " + ex.Message + (yarimKaldi ? "\nYarım kalan kayıt silindi." : ""),
                    "Hata", MesajTuru.Hata);
                return;
            }

            if (hedefeUlasildi) _ = KaydiTamamlaAsync();
        }

        /// <summary>
        /// Yakalama modunda tek bir kareyi değerlendirir; uygunsa yüzü kaydeder ve durum yazısını günceller.
        /// Çerçeve çizilmeden önce çağrılmalıdır.
        /// </summary>
        /// <returns>Hedef kare sayısına ulaşıldıysa true.</returns>
        private bool KareyiIsle(Mat frame, System.Drawing.Rectangle[] yuzler)
        {
            string uyari = null;

            if (yuzler.Length != 1)
                uyari = "Kadrajda tek kişi olmalı";
            else if (yuzler[0].Width < MinYuzBoyutu || yuzler[0].Height < MinYuzBoyutu)
                uyari = "Biraz yaklaşın";
            else if (!_sonKayitSayaci.IsRunning || _sonKayitSayaci.ElapsedMilliseconds >= KareAraligiMs)
            {
                using (var yuz = new Mat(frame, yuzler[0])) // henüz çizim yapılmamış karenin bölgesi
                {
                    if (Bulanik(yuz))
                    {
                        uyari = "Görüntü bulanık, sabit durun";
                    }
                    else
                    {
                        _kaydedilenler.Add(_tanima.Classifier.SaveFace(yuz, _ogrenciNo));
                        _sonKayitSayaci.Restart();
                        ilerleme.Value = _kaydedilenler.Count;
                    }
                }
            }
            // Aralık dolmadıysa sadece beklenir, uyarı yazılmaz.

            int kaydedilen = _kaydedilenler.Count;
            lblDurum.Text = (uyari ?? Yonlendirme(kaydedilen)) + "  (" + kaydedilen + "/" + HedefKareSayisi + ")";
            return kaydedilen >= HedefKareSayisi;
        }

        /// <summary>Yüzün gri halindeki Laplacian varyansı eşiğin altındaysa true döner.</summary>
        private static bool Bulanik(Mat yuzBgr)
        {
            using (var gri = new Mat())
            using (var laplacian = new Mat())
            {
                CvInvoke.CvtColor(yuzBgr, gri, ColorConversion.Bgr2Gray);
                CvInvoke.Laplacian(gri, laplacian, DepthType.Cv64F);

                var ortalama = new MCvScalar();
                var stdSapma = new MCvScalar();
                CvInvoke.MeanStdDev(laplacian, ref ortalama, ref stdSapma);

                return stdSapma.V0 * stdSapma.V0 < BulaniklikEsigi;
            }
        }

        private static string Yonlendirme(int kaydedilen)
        {
            if (kaydedilen <= 4) return "Kameraya düz bakın";
            if (kaydedilen <= 7) return "Başınızı hafifçe sağa çevirin";
            if (kaydedilen <= 10) return "Başınızı hafifçe sola çevirin";
            return "Başınızı hafifçe yukarı/aşağı eğin";
        }

        /// <summary>
        /// Önce modeli eğitir, sonra öğrenciyi kaydeder. Herhangi bir adım başarısız olursa yakalanan
        /// yüzleri siler, modeli kayıt öncesi haline döndürür ve formu başa alır; json'a hiçbir şey yazılmaz.
        /// </summary>
        private async Task KaydiTamamlaAsync()
        {
            _yakalaniyor = false; // önizleme sürer, yeni kare kaydedilmez
            lblDurum.Text = "Kaydediliyor...";
            Cursor = new Cursor(StandardCursorType.Wait);
            try
            {
                // Kaydet en son: ondan önceki her hata json'a dokunmadan geri alınabilir
                if (!_tanima.Classifier.Train())
                    throw new InvalidOperationException("Model eğitilemedi: kaydedilen yüz resimleri okunamadı.");

                _servis.Kaydet(new OgrenciKayitIstegi
                {
                    OgrenciNo = _ogrenciNo,
                    AdSoyad = _adSoyad,
                    RizaVerildi = true,
                    RizaTarihi = DateTime.Now,
                    RizaSurumu = RizaMetni.Surum
                });
            }
            catch (Exception ex)
            {
                YarimKaydiGeriAl();

                // Train başta modeli sıfırladığı için, hata Train'de olsa da model kayıt öncesi haline döndürülmeli
                string ek = "";
                try
                {
                    _tanima.Classifier.Train();
                }
                catch (Exception)
                {
                    ek = "\nTanıma modeli yeniden eğitilemedi, Ayarlar ekranından 'Modeli Yeniden Eğit'e basın.";
                }

                Cursor = Cursor.Default;
                YakalamaModu(false);
                await Mesaj.Goster(this, "Kayıt tamamlanamadı: " + ex.Message + ek, "Hata", MesajTuru.Hata);
                return;
            }
            Cursor = Cursor.Default;

            _tamamlandi = true;
            KamerayiKapat();
            // Kayıttan sonra kuyruğa girer: sunucuda önce öğrenci oluşur, sonra derslere yazılır
            var dersler = dersPaneli.YeniSecilenler;
            if (dersler.Count > 0 && _servis is SunuculuOgrenciServisi sunuculu)
                sunuculu.DerslereEkle(_ogrenciNo, dersler);

            await Mesaj.Goster(this,
                "Kayıt tamamlandı: " + _adSoyad + " (" + _ogrenciNo + "), " + _kaydedilenler.Count + " yüz" +
                (dersler.Count > 0
                    ? "\nDersler: " + string.Join(", ", dersler.Select(d => d.Kod))
                    : "\nDers seçilmedi; öğrenci listesinden ya da öğretmen panelinden derse eklenebilir."),
                "Kayıt tamamlandı", MesajTuru.Basari);
            Close(true);
        }

        /// <summary>Bu oturumda kaydedilen yüz resimlerini siler. Silinemeyen dosya diğerlerini engellemez.</summary>
        private void YarimKaydiGeriAl()
        {
            foreach (var yol in _kaydedilenler)
            {
                try
                {
                    if (File.Exists(yol)) File.Delete(yol);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            _kaydedilenler.Clear();
        }

        /// <summary>Yakalama moduna girer ya da yakalama öncesi duruma döner.</summary>
        private void YakalamaModu(bool acik)
        {
            _yakalaniyor = acik;
            txtOgrenciNo.IsEnabled = txtAdSoyad.IsEnabled = chkRiza.IsEnabled = !acik;
            ilerleme.Value = 0;

            if (acik)
            {
                btnBaslat.IsEnabled = false;
                lblDurum.Text = Yonlendirme(0) + "  (0/" + HedefKareSayisi + ")";
            }
            else
            {
                Dogrula();
            }
        }

        /// <summary>Tek yüzü yeşil, birden fazla yüzün hepsini sarı çerçeveyle çizer.</summary>
        private static void CerceveCiz(Mat frame, System.Drawing.Rectangle[] yuzler)
        {
            var renk = yuzler.Length == 1 ? new MCvScalar(0, 200, 0) : new MCvScalar(0, 255, 255); // BGR
            foreach (var yuz in yuzler)
                CvInvoke.Rectangle(frame, yuz, renk, 2);
        }

        /// <summary>Girdileri denetler; "Kaydı Başlat" düğmesini ve durum yazısını günceller.</summary>
        private void Dogrula()
        {
            if (_yakalaniyor) return; // yakalama sırasında düğme pasif kalır, durum yazısı yakalamaya aittir

            string eksik = IlkEksik();
            btnBaslat.IsEnabled = eksik == null;
            lblDurum.Text = eksik ?? "Hazır. Kaydı başlatabilirsiniz.";
        }

        /// <summary>İlk eksik koşulun mesajını döndürür; eksik yoksa null döner.</summary>
        private string IlkEksik()
        {
            if (_capture == null) return "Kamera açık değil, kayıt yapılamaz";
            // Numara kuralı API ile aynı yerden gelir: kamera ve sunucu birbirinden farklı kural uygulamaz
            if (!Yoklama.Ortak.OgrenciNoKurali.GecerliMi((txtOgrenciNo.Text ?? "").Trim())) return Yoklama.Ortak.OgrenciNoKurali.Aciklama;
            if ((txtAdSoyad.Text ?? "").Trim().Length < 3) return "Ad soyad girin";
            if (chkRiza.IsChecked != true) return "Rıza metnini onaylayın";
            return null;
        }

        private async Task BaslatAsync()
        {
            string no = (txtOgrenciNo.Text ?? "").Trim();
            try
            {
                if (_servis.Var(no))
                {
                    await Mesaj.Goster(this, "Bu öğrenci numarası zaten kayıtlı", "Uyarı", MesajTuru.Uyari);
                    return;
                }
            }
            catch (Exception ex) // bozuk (InvalidOperationException) veya okunamayan kayıt dosyası
            {
                await Mesaj.Goster(this, ex.Message, "Hata", MesajTuru.Hata);
                return;
            }

            _ogrenciNo = no; // dosya adı kimliği: isim değil öğrenci no
            _adSoyad = (txtAdSoyad.Text ?? "").Trim();
            _kaydedilenler.Clear();
            _sonKayitSayaci.Reset(); // ilk uygun kare beklemeden kaydedilsin
            YakalamaModu(true);
        }

        private void Kapaniyor()
        {
            KamerayiKapat();
            // İptal ve pencereyi kapatma buradan geçer; tamamlanmamış kaydın yüzleri silinir
            if (!_tamamlandi) YarimKaydiGeriAl();
            onizleme.Temizle();
        }
    }
}
