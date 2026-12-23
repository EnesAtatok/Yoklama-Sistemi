using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Emgu.CV;
using Yoklama.Arayuz;
using Yoklama.Ortak;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Kamera istasyonunun ana ekranı. Üstte başlık (logo, durum rozetleri, Öğrenciler / Ayarlar), solda kamera,
    /// sağda ders oturumu, sayaç ve son gelenler kartları, altta durum çubuğu. Eğitim, test modu, eşik ve
    /// gönderim kaydı "Ayarlar" penceresinde.
    /// Eski "Kişi adı / Yüzü Kaydet" alanları kaldırıldı: rıza almadan ve isimle yüz kaydediyordu (KVKK).
    /// Öğrenci kaydı yalnızca "Öğrenciler" ekranından, rıza onayıyla yapılır.
    /// </summary>
    public class AnaPencere : Window
    {
        // Kamera ve tanıma
        private readonly KameraGoruntusu kamera = new KameraGoruntusu();
        private readonly Button btnCamera = new Button { Content = "Kamerayı Başlat", Width = 190, Height = 40 };
        private readonly Anahtar chkRecognize = new Anahtar("Yüz tanıma") { Width = 150 };
        private readonly TextBlock lblYuzBilgi = new TextBlock { Foreground = Tema.SolukMetin, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };

        // Başlık: rozetler ve ekran düğmeleri
        private readonly Rozet rozetSunucu = new Rozet();
        private readonly Rozet rozetOturum = new Rozet();
        private readonly Button btnOgrenciKaydi = new Button { Content = "Öğrenciler" };
        private readonly Button btnAyarlar = new Button { Content = "Ayarlar" };

        // Ayarlar penceresindekiler (pencere ilk açılışta kurulur, kapatınca gizlenir)
        private readonly Button btnTrain = new Button { Content = "Modeli Yeniden Eğit", HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly Anahtar chkTestModu = new Anahtar("Test modu (ad yerine no ve uzaklık)");
        private readonly NumericUpDown numEsik = new NumericUpDown { Minimum = 1, Maximum = 300, Value = 80, Increment = 1, FormatString = "0", Width = 120 };
        private readonly ObservableCollection<string> _gonderimKaydi = new ObservableCollection<string>();
        private Window _ayarlar;
        private bool _kapaniyor;

        // Alt durum çubuğu
        private readonly DurumCubugu durumCubugu = new DurumCubugu();

        // Yoklama (sunucu)
        private readonly ComboBox cmbOturum = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly Button btnOturumYenile = new Button { Content = "Yenile", Margin = new Thickness(8, 0, 0, 0) };
        private readonly Anahtar chkYoklamaGonder = new Anahtar("Tanınanları yoklamaya gönder");
        private readonly TextBlock lblSunucu = Tema.Aciklama();
        private readonly DispatcherTimer gonderimTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly DispatcherTimer oturumTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        private YoklamaIstemcisi _istemci;
        private YoklamaGonderici _gonderici;
        private GidenKutusu _kutu;
        private bool _anahtarUyarisiGosterildi;
        private bool _beklemeYazildi;

        // Sayaç ve son gelenler (seçili oturum için)
        private readonly TextBlock lblGelen = new TextBlock { FontSize = Tema.YaziSayac, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Bottom };
        private readonly TextBlock lblToplam = new TextBlock { FontSize = Tema.YaziBaslik, FontWeight = FontWeight.SemiBold, Foreground = Tema.SolukMetin, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 7) };
        private readonly TextBlock lblYuzde = new TextBlock { FontSize = Tema.YaziBaslik, FontWeight = FontWeight.SemiBold, Foreground = Tema.BasariKoyu, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        private readonly IlerlemeCubugu ilerleme = new IlerlemeCubugu { Margin = new Thickness(0, 8, 0, 0) };
        private readonly SonGelenListesi lstSonGelenler = new SonGelenListesi("Henüz kimse gelmedi.\nYoklama açıkken tanınan öğrenciler burada görünür.");
        private readonly HashSet<string> _gelenler = new HashSet<string>();
        private int? _sayacOturumId;
        private int? _toplam;
        // Öğretmenin panelden yaptığı düzeltmeler (geri alma, elle geldi) sayaca yansısın diye durum düzenli alınır
        private readonly DispatcherTimer durumTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private bool _durumAliniyor;
        private int _yerelEkleme; // istek sürerken kameradan gelen eklenirse eski yanıt onu silmesin

        private VideoCapture _capture;
        private BusinessRecognition _recognition;
        private IOgrenciServisi _ogrenciServisi;
        private Dictionary<string, string> _adlar = new Dictionary<string, string>();

        public AnaPencere()
        {
            ArayuzuKur();
            Opened += async (s, e) => await AcilinceAsync();
            Closing += AnaPencere_Closing;
            timer.Tick += Timer_Tick;
            gonderimTimer.Tick += GonderimTimer_Tick;
            durumTimer.Tick += async (s, e) => await OturumDurumunuEsitleAsync();
            // Öğretmen oturumu kapatıp yenisini açınca kamera eski oturumda kalmasın:
            // liste düzenli yenilenir, seçili oturum kapandıysa ve tek açık oturum varsa o seçilir.
            oturumTimer.Tick += async (s, e) =>
            {
                if (btnOturumYenile.IsEnabled && !cmbOturum.IsDropDownOpen) await OturumlariYenileAsync(sessiz: true);
            };
        }

        // ---------------------------------------------------------------- arayüz

        private void ArayuzuKur()
        {
            Title = "Yoklama Sistemi - Kamera";
            Width = 1160;
            Height = 720;
            MinWidth = 960;
            MinHeight = 620;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            // Kamera ve altındaki düğmeler
            btnCamera.Click += BtnCamera_Click;
            Tema.BirincilYap(btnCamera);
            chkRecognize.Margin = new Thickness(20, 0, 0, 0);
            var kameraAlti = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"), Margin = new Thickness(0, 12, 0, 0) };
            Grid.SetColumn(chkRecognize, 1);
            Grid.SetColumn(lblYuzBilgi, 2);
            kameraAlti.Children.Add(btnCamera);
            kameraAlti.Children.Add(chkRecognize);
            kameraAlti.Children.Add(lblYuzBilgi);
            DockPanel.SetDock(kameraAlti, Dock.Bottom);
            var sol = new DockPanel { Children = { kameraAlti, kamera } };

            // Sağdaki kartlar
            var sayacKarti = SayacKartiniOlustur();
            sayacKarti.Margin = new Thickness(0, 12);
            DockPanel.SetDock(sayacKarti, Dock.Top);
            var oturumKarti = OturumKartiniOlustur();
            DockPanel.SetDock(oturumKarti, Dock.Top);
            var sag = new DockPanel { Children = { oturumKarti, sayacKarti, new Kart("SON GELENLER", lstSonGelenler) } };

            var orta = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,380"), Margin = new Thickness(16) };
            Grid.SetColumn(sag, 2);
            orta.Children.Add(sol);
            orta.Children.Add(sag);

            // Ayarlar penceresindeki kontroller (değerleri pencere açılmadan da kullanılır)
            chkTestModu.Degisti += (s, e) =>
            {
                if (_recognition != null) _recognition.TestModu = chkTestModu.Acik;
            };
            numEsik.ValueChanged += (s, e) =>
            {
                if (_recognition != null && numEsik.Value.HasValue) _recognition.Classifier.Threshold = (double)numEsik.Value.Value;
                kamera.SagUstBilgi = "Eşik " + (numEsik.Value ?? 0).ToString("0");
            };
            btnTrain.Click += BtnTrain_Click;
            kamera.SagUstBilgi = "Eşik " + (numEsik.Value ?? 0).ToString("0");

            Content = new DockPanel { Children = { BaslikOlustur(), durumCubugu, orta } };
            SayaciGoster();
            RozetleriGuncelle();
        }

        private BaslikCubugu BaslikOlustur()
        {
            var baslik = new BaslikCubugu("Yoklama Sistemi", "Kamera istasyonu · yüz tanımalı yoklama");
            btnOgrenciKaydi.Click += BtnOgrenciKaydi_Click;
            btnAyarlar.Click += (s, e) => AyarlariGoster();
            rozetSunucu.Margin = new Thickness(0, 0, 6, 0);
            baslik.Sag.Children.Add(rozetOturum);
            baslik.Sag.Children.Add(rozetSunucu);
            baslik.Sag.Children.Add(btnOgrenciKaydi);
            baslik.Sag.Children.Add(btnAyarlar);
            return baslik;
        }

        private Kart OturumKartiniOlustur()
        {
            cmbOturum.SelectionChanged += (s, e) => SeciliOturumuUygula();
            btnOturumYenile.Click += async (s, e) => await OturumlariYenileAsync();
            chkYoklamaGonder.Degisti += (s, e) =>
            {
                if (chkYoklamaGonder.Acik) chkRecognize.Acik = true; // tanıma kapalıyken gönderecek bir şey olmaz
                SeciliOturumuUygula();
            };

            var secim = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(btnOturumYenile, 1);
            secim.Children.Add(cmbOturum);
            secim.Children.Add(btnOturumYenile);

            chkYoklamaGonder.Margin = new Thickness(0, 12, 0, 8);
            lblSunucu.MinHeight = 32;
            return new Kart("DERS OTURUMU", new StackPanel { Children = { secim, chkYoklamaGonder, lblSunucu } });
        }

        private Kart SayacKartiniOlustur()
        {
            var sayi = new StackPanel { Orientation = Orientation.Horizontal, Children = { lblGelen, lblToplam } };
            var ust = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            Grid.SetColumn(lblYuzde, 1);
            ust.Children.Add(sayi);
            ust.Children.Add(lblYuzde);
            return new Kart("BU DERSE GELEN", new StackPanel { Children = { ust, ilerleme } });
        }

        /// <summary>Ayarlar penceresi: test modu, eşik, modeli yeniden eğitme ve gönderim kaydı.</summary>
        private void AyarlariGoster()
        {
            if (_ayarlar == null)
            {
                _ayarlar = new Window
                {
                    Title = "Ayarlar",
                    Width = 440,
                    Height = 560,
                    CanResize = false,
                    ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                // Kapatınca yok olmasın, gizlensin: kontroller ve gönderim kaydı korunur
                _ayarlar.Closing += (s, e) =>
                {
                    if (_kapaniyor) return;
                    e.Cancel = true;
                    _ayarlar.Hide();
                };

                var esik = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 14, 0, 4) };
                var lblEsik = Tema.Etiket("Eşik (uzaklık)");
                lblEsik.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(numEsik, 1);
                esik.Children.Add(lblEsik);
                esik.Children.Add(numEsik);
                btnTrain.Margin = new Thickness(0, 12, 0, 0);
                var tanima = new Kart("TANIMA", new StackPanel
                {
                    Children =
                    {
                        chkTestModu, esik,
                        Tema.Aciklama("Küçük değer daha katı: yanlış tanıma azalır, tanınmayan öğrenci artar."),
                        btnTrain
                    }
                });
                DockPanel.SetDock(tanima, Dock.Top);

                var kayit = new Kart("GÖNDERİM KAYDI (EN YENİ ÜSTTE)", new ListBox
                {
                    ItemsSource = _gonderimKaydi,
                    FontSize = Tema.YaziKucuk,
                    BorderThickness = new Thickness(0)
                }) { Margin = new Thickness(0, 12, 0, 0) };

                var baslik = new BaslikCubugu("Ayarlar", "Tanıma ayarları ve sunucuya gönderilen işler");
                _ayarlar.Content = new DockPanel
                {
                    Children = { baslik, new DockPanel { Margin = new Thickness(16), Children = { tanima, kayit } } }
                };
            }
            if (!_ayarlar.IsVisible) _ayarlar.Show(this);
            _ayarlar.Activate();
        }

        /// <summary>Başlıktaki oturum ve sunucu rozetlerini günceller.</summary>
        private void RozetleriGuncelle()
        {
            var secili = cmbOturum.SelectedItem as OturumSecenegi;
            if (secili != null && chkYoklamaGonder.Acik)
                rozetOturum.Ayarla(secili.Oturum.DersKod + " · yoklama açık", Tema.RozetMavi);
            else if (secili != null)
                rozetOturum.Ayarla(secili.Oturum.DersKod + " · gönderim kapalı", Tema.RozetGri);
            else
                rozetOturum.Ayarla("Oturum seçilmedi", Tema.RozetGri);
        }

        private void SunucuRozeti(string metin, RozetRenk renk) => rozetSunucu.Ayarla(metin, renk);

        // ---------------------------------------------------------------- sayaç

        /// <summary>Seçili oturum değiştiyse sayacı sıfırlar ve dersin öğrenci sayısını sunucudan alır.</summary>
        private async void SayaciOturumaGetir(OturumSecenegi secili)
        {
            int? yeniId = secili?.Oturum.Id;
            if (yeniId == _sayacOturumId) return;

            _sayacOturumId = yeniId;
            _toplam = null;
            _gelenler.Clear();
            lstSonGelenler.Temizle();
            SayaciGoster();

            if (secili == null || _istemci == null) return;
            try
            {
                var ogrenciler = await _istemci.DersOgrencileriniGetirAsync(secili.Oturum.DersId);
                if (_sayacOturumId == yeniId) // bu arada başka oturum seçilmediyse
                {
                    _toplam = ogrenciler.Count;
                    SayaciGoster();
                }
            }
            catch (InvalidOperationException) { } // toplam bilinmez, sayaç yine çalışır
            await OturumDurumunuEsitleAsync(); // bu oturuma daha önce gelenler de görünsün
        }

        private void SayaciGoster()
        {
            if (_sayacOturumId == null)
            {
                lblGelen.Text = "–";
                lblToplam.Text = "  oturum seçilmedi";
                lblYuzde.Text = "";
                ilerleme.Oran = 0;
                return;
            }
            lblGelen.Text = _gelenler.Count.ToString();
            lblToplam.Text = "  / " + (_toplam?.ToString() ?? "?") + " öğrenci";
            if (_toplam > 0)
            {
                double oran = (double)_gelenler.Count / _toplam.Value;
                lblYuzde.Text = "%" + Math.Round(oran * 100);
                ilerleme.Oran = oran;
            }
            else
            {
                lblYuzde.Text = "";
                ilerleme.Oran = 0;
            }
        }

        /// <summary>Sunucunun kabul ettiği yoklamayı sayaca ve son gelenlere ekler.</summary>
        private void GeleniEkle(BekleyenIs isim, YoklamaKaydiDto kayit, string kim, bool yeni)
        {
            if (isim.Yoklama == null || isim.Yoklama.OturumId != _sayacOturumId) return;
            if (kayit != null && !kayit.Geldi)
            {
                // Eski bir tanımanın tekrar gönderimi: öğretmenin "gelmedi" kararı korunur
                kamera.BildirimGoster(kim + " gelmedi olarak işaretli", "Öğretmen düzeltmiş; gerekirse panelden değiştirilir", false);
                return;
            }
            if (!_gelenler.Add(isim.OgrenciNo)) return;
            _yerelEkleme++;

            // Zaten kayıtlıysa ilk geliş saati sunucudaki kayıttan alınır
            DateTime zaman = kayit != null
                ? (kayit.Zaman.Kind == DateTimeKind.Local ? kayit.Zaman : DateTime.SpecifyKind(kayit.Zaman, DateTimeKind.Utc).ToLocalTime())
                : isim.Yoklama.Zaman?.LocalDateTime ?? DateTime.Now;
            lstSonGelenler.BasaEkle(new SonGelen(kim, isim.OgrenciNo, zaman));
            SayaciGoster();
            if (yeni)
                kamera.BildirimGoster("Hoş geldin, " + kim, isim.OgrenciNo + " · yoklamaya işlendi", true);
        }

        /// <summary>
        /// Seçili oturumun güncel durumunu sunucudan alır: sayaç ve son gelenler öğretmenin paneliyle aynı olur.
        /// Öğretmenin geri aldığı öğrenci listeden çıkar ve kamera onu yeniden tanırsa tekrar gönderilir.
        /// </summary>
        private async Task OturumDurumunuEsitleAsync()
        {
            int? oturumId = _sayacOturumId;
            if (oturumId == null || _istemci == null || _durumAliniyor) return;
            _durumAliniyor = true;
            int eklemeOnce = _yerelEkleme;
            try
            {
                KameraOturumDurumuDto durum;
                try { durum = await _istemci.OturumDurumunuGetirAsync(oturumId.Value); }
                catch (Exception ex) when (ex is InvalidOperationException || ex is System.Text.Json.JsonException ||
                                           ex is System.Net.Http.HttpRequestException) { return; } // sunucu yoksa yerel sayaç gösterilmeye devam eder
                // Bu arada başka oturum seçildiyse ya da kameradan yeni gelen eklendiyse bu yanıt eski: sonraki turu bekle
                if (_sayacOturumId != oturumId || _yerelEkleme != eklemeOnce) return;

                var sunucudakiler = new HashSet<string>();
                foreach (var g in durum.Gelenler) sunucudakiler.Add(g.OgrenciNo);

                foreach (var no in _gelenler)
                    if (!sunucudakiler.Contains(no))
                    {
                        _gonderici?.OturumdanUnut(oturumId.Value, no);
                        SatirEkle("↺ " + (_adlar.TryGetValue(no, out var ad) ? ad : no) + " öğretmen tarafından geri alındı");
                    }

                bool degisti = durum.Toplam != _toplam || !sunucudakiler.SetEquals(_gelenler);
                _toplam = durum.Toplam;
                if (!degisti) return;

                _gelenler.Clear();
                _gelenler.UnionWith(sunucudakiler);
                var satirlar = new List<SonGelen>();
                foreach (var g in durum.Gelenler) // sunucu en son geleni başta verir
                    satirlar.Add(new SonGelen(g.AdSoyad, g.OgrenciNo, DateTime.SpecifyKind(g.Zaman, DateTimeKind.Utc).ToLocalTime()));
                lstSonGelenler.Doldur(satirlar);
                SayaciGoster();
            }
            finally
            {
                _durumAliniyor = false;
            }
        }

        // ---------------------------------------------------------------- oturum ve gönderim

        /// <summary>Açık oturumları sunucudan alır; önceki seçim hâlâ açıksa korunur.</summary>
        private async Task OturumlariYenileAsync(bool sessiz = false)
        {
            if (_istemci == null) return;
            btnOturumYenile.IsEnabled = false;
            if (!sessiz) lblSunucu.Text = "Oturumlar alınıyor...";
            try
            {
                var oturumlar = await _istemci.AktifOturumlariGetirAsync();
                int? onceki = (cmbOturum.SelectedItem as OturumSecenegi)?.Oturum.Id;

                var secenekler = new List<OturumSecenegi>();
                foreach (var o in oturumlar) secenekler.Add(new OturumSecenegi(o));
                int secilecek = secenekler.FindIndex(s => s.Oturum.Id == onceki);
                if (secilecek < 0 && secenekler.Count == 1) secilecek = 0; // tek açık oturum varsa onu seç
                cmbOturum.ItemsSource = secenekler;
                cmbOturum.SelectedIndex = secilecek;

                SunucuRozeti("Sunucu bağlı", Tema.RozetYesil);
                SeciliOturumuUygula();
                if (oturumlar.Count == 0)
                    lblSunucu.Text = "Açık oturum yok. Öğretmen oturum başlatınca 'Yenile'ye basın.";
            }
            catch (InvalidOperationException ex)
            {
                lblSunucu.Text = ex.Message;
                SunucuRozeti("Sunucuya ulaşılamıyor", Tema.RozetKirmizi);
            }
            finally
            {
                btnOturumYenile.IsEnabled = true;
            }
        }

        private void SeciliOturumuUygula()
        {
            RozetleriGuncelle();
            if (_gonderici == null) return;
            var secili = cmbOturum.SelectedItem as OturumSecenegi;
            SayaciOturumaGetir(secili);
            _gonderici.OturumSec(chkYoklamaGonder.Acik ? secili?.Oturum.Id : null);

            if (secili == null)
                lblSunucu.Text = cmbOturum.ItemCount == 0 ? lblSunucu.Text : "Bir oturum seçin.";
            else if (!chkYoklamaGonder.Acik)
                lblSunucu.Text = "Göndermek için anahtarı açın.";
            else
                lblSunucu.Text = "Tanınan öğrenciler bu oturuma gönderiliyor.";
        }

        private async void GonderimTimer_Tick(object sender, EventArgs e)
        {
            if (_kutu == null || _istemci == null) return;
            var olaylar = await _kutu.IsleAsync(_istemci);
            foreach (var olay in olaylar) GonderimiGoster(olay);
        }

        private void GonderimiGoster(GonderimOlayi olay)
        {
            var y = olay.Yanit;
            var isim = olay.Is;
            string no = isim.OgrenciNo;
            string kim = y.Kayit?.AdSoyad ?? y.Ogrenci?.AdSoyad ?? isim.Ogrenci?.AdSoyad ??
                         (_adlar.TryGetValue(no, out var ad) ? ad : no);

            bool bekliyor = y.Durum == GonderimDurumu.Gecici || y.Durum == GonderimDurumu.AnahtarHatali;
            if (bekliyor)
            {
                // Sunucu kapalıyken her saniye aynı satır eklenmesin: bir kez yaz, durumu etikette göster
                lblSunucu.Text = (y.Durum == GonderimDurumu.AnahtarHatali ? "Cihaz anahtarı geçersiz." : y.Mesaj) +
                                 "\nKuyrukta bekleyen: " + _kutu.Sayi + " (tekrar denenecek)";
                if (y.Durum == GonderimDurumu.AnahtarHatali) SunucuRozeti("Cihaz anahtarı geçersiz", Tema.RozetKirmizi);
                else SunucuRozeti("Çevrimdışı · " + _kutu.Sayi + " bekliyor", Tema.RozetSari);
                if (_beklemeYazildi) return;
                _beklemeYazildi = true;
                if (y.Durum == GonderimDurumu.AnahtarHatali && !_anahtarUyarisiGosterildi)
                {
                    _anahtarUyarisiGosterildi = true;
                    _ = Mesaj.Goster(this, "Sunucu cihaz anahtarını kabul etmedi. " + SunucuAyarlari.DosyaAdi +
                                          " dosyasındaki \"cihazAnahtari\" değerini kontrol edin. Kayıtlar kuyrukta bekliyor.",
                        "Sunucuya gönderilemedi", MesajTuru.Uyari);
                }
                SatirEkle("… " + (y.Durum == GonderimDurumu.AnahtarHatali ? "Cihaz anahtarı geçersiz" : y.Mesaj) +
                          " Bekleyen işler saklandı.");
                return;
            }

            SunucuRozeti("Sunucu bağlı", Tema.RozetYesil);
            if (_beklemeYazildi)
            {
                _beklemeYazildi = false;
                SeciliOturumuUygula(); // etiketteki bekleme mesajını kaldır
            }

            bool yeni = y.Durum == GonderimDurumu.Kaydedildi;
            bool zaten = y.Durum == GonderimDurumu.ZatenVardi;
            if (isim.Tur == IsTuru.Yoklama && y.Durum == GonderimDurumu.Reddedildi)
                _gonderici?.Reddedildi(isim.Yoklama.OturumId, no, y.Kod, DateTimeOffset.Now);
            string satir;
            switch (isim.Tur)
            {
                case IsTuru.Yoklama:
                    if (yeni || zaten) GeleniEkle(isim, y.Kayit, kim, yeni);
                    else kamera.BildirimGoster(kim + " yoklamaya eklenemedi", y.Mesaj, false);
                    satir = yeni ? "✓ " + kim + " geldi"
                          : zaten ? "= " + kim + " zaten kayıtlı"
                          : "✗ " + kim + ": " + y.Mesaj;
                    break;
                case IsTuru.OgrenciKaydet:
                    if (zaten) return; // açılıştaki eşitleme: sunucuda zaten var, gösterecek bir şey yok
                    if (y.Kod == YoklamaIstemcisi.NumaraKullanimda)
                        kamera.BildirimGoster(kim + " yoklamaya yazılamıyor", no + " numarası sunucuda başka birine kayıtlı", false);
                    satir = yeni ? "+ " + kim + " sunucuya kaydedildi"
                          : "✗ " + kim + " sunucuya kaydedilemedi: " + y.Mesaj;
                    break;
                case IsTuru.DerseEkle:
                    satir = yeni || zaten ? "+ " + kim + " → " + isim.DersKod + " dersine eklendi"
                          : "✗ " + kim + " " + isim.DersKod + " dersine eklenemedi: " + y.Mesaj;
                    break;
                default: // OgrenciSil
                    satir = yeni || zaten ? "− " + no + " sunucudan silindi"
                          : "✗ " + no + " sunucudan silinemedi: " + y.Mesaj;
                    break;
            }
            SatirEkle(satir);
        }

        private void SatirEkle(string satir)
        {
            _gonderimKaydi.Insert(0, DateTime.Now.ToString("HH:mm:ss") + " " + satir);
            while (_gonderimKaydi.Count > 200) _gonderimKaydi.RemoveAt(_gonderimKaydi.Count - 1);
        }

        /// <summary>Açık oturum listesindeki bir satır.</summary>
        private sealed class OturumSecenegi
        {
            public OturumSecenegi(AktifOturumDto oturum) { Oturum = oturum; }
            public AktifOturumDto Oturum { get; }
            public override string ToString() =>
                Oturum.DersKod + " - " + Oturum.DersAd + " (#" + Oturum.Id + ", " +
                Oturum.Baslangic.ToLocalTime().ToString("HH:mm") + ")";
        }

        // ---------------------------------------------------------------- açılış

        private async Task AcilinceAsync()
        {
            try
            {
                string baseDir = AppContext.BaseDirectory;
                _recognition = new BusinessRecognition(
                    Path.Combine(baseDir, "haarcascade_frontalface_default.xml"),
                    Path.Combine(baseDir, "TrainedFaces"));
                numEsik.Value = (decimal)Math.Max(1, Math.Min(300, _recognition.Classifier.Threshold));
                _recognition.KareyeCiz = false; // çerçeve ve isim KameraGoruntusu'nde çizilir

                // Sunucuya gidecek işler (yoklama, öğrenci kaydı/silme) diskte sırayla bekler
                _kutu = new GidenKutusu(_recognition.Classifier.FacesFolder);
                if (_kutu.YuklemeUyarisi != null)
                    await Mesaj.Goster(this, _kutu.YuklemeUyarisi, "Uyarı", MesajTuru.Uyari);

                var sunuculu = new SunuculuOgrenciServisi(
                    new YerelOgrenciServisi(Path.Combine(_recognition.Classifier.FacesFolder, "ogrenciler.json")),
                    _kutu);
                _ogrenciServisi = sunuculu;
                _gonderici = new YoklamaGonderici(_kutu);
                sunuculu.OgrenciSilindi += no => _gonderici.OgrenciUnut(no);
                await AdlariYukleAsync();
                try { sunuculu.SunucuyaEsitle(); }
                catch (InvalidOperationException) { } // kayıt dosyası bozuk: AdlariYukle zaten uyardı
                // Ad, her karede dosyadan değil bellekteki listeden okunur
                _recognition.AdCozucu = no => _adlar.TryGetValue(no, out var ad) ? ad : null;

                SetStatus("Hazır. Kamerayı başlatın, sonra derse ait oturumu seçip yoklamayı açın.");
                KayitliYuzGoster();
            }
            catch (Exception ex)
            {
                btnCamera.IsEnabled = btnTrain.IsEnabled = btnOgrenciKaydi.IsEnabled = chkRecognize.IsEnabled = false;
                chkTestModu.IsEnabled = numEsik.IsEnabled = false;
                chkYoklamaGonder.IsEnabled = btnOturumYenile.IsEnabled = false;
                await Mesaj.Goster(this, ex.Message, "Başlatma hatası", MesajTuru.Hata);
                return;
            }

            await SunucuyaBaglanAsync();
        }

        /// <summary>
        /// Sunucu ayarını okur ve açık oturumları ister. Sunucu kapalıysa tanıma yine çalışır,
        /// işler kuyrukta bekler. Ayar hatalıysa da işler kuyrukta kalır (ayar düzeltilip program yeniden açılınca gider).
        /// </summary>
        private async Task SunucuyaBaglanAsync()
        {
            SunucuRozeti("Sunucuya bağlanıyor", Tema.RozetGri);
            try
            {
                _istemci = new YoklamaIstemcisi(SunucuAyarlari.Yukle(AppContext.BaseDirectory));
                if (_ogrenciServisi is SunuculuOgrenciServisi sunuculu) sunuculu.Istemci = _istemci; // ders seçimi için
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is UriFormatException || ex is IOException)
            {
                lblSunucu.Text = "Sunucu ayarı hatalı: " + ex.Message;
                SunucuRozeti("Sunucu ayarı hatalı", Tema.RozetKirmizi);
                chkYoklamaGonder.IsEnabled = btnOturumYenile.IsEnabled = false;
                return;
            }
            gonderimTimer.Start();
            oturumTimer.Start();
            durumTimer.Start();
            await OturumlariYenileAsync();
        }

        // ---------------------------------------------------------------- kamera

        private async void BtnCamera_Click(object sender, EventArgs e)
        {
            if (timer.IsEnabled) { StopCamera(); return; }

            Cursor = new Cursor(StandardCursorType.Wait);
            try
            {
                _capture = Kamera.Ac();
            }
            finally
            {
                Cursor = Cursor.Default;
            }
            if (_capture == null)
            {
                await Mesaj.Goster(this, Kamera.AcilamadiMesaji, "Kamera", MesajTuru.Uyari);
                return;
            }
            timer.Start();
            btnCamera.Content = "Kamerayı Durdur";
            Tema.IkincilYap(btnCamera);
            kamera.Canli = true;
        }

        private void StopCamera()
        {
            timer.Stop();
            _capture?.Dispose();
            _capture = null;
            btnCamera.Content = "Kamerayı Başlat";
            Tema.BirincilYap(btnCamera);
            kamera.Canli = false;
            kamera.Temizle();
            lblYuzBilgi.Text = "";
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_capture == null || _recognition == null) return;
            try
            {
                using (var frame = _capture.QueryFrame())
                {
                    if (frame == null || frame.IsEmpty) return;

                    Mat face;
                    int count = _recognition.Process(frame, chkRecognize.Acik, out face);
                    face?.Dispose(); // kayıt ekranı kendi karelerini alır; burada yüz saklanmaz

                    if (_gonderici != null && chkRecognize.Acik)
                    {
                        var simdi = DateTimeOffset.Now;
                        foreach (var t in _recognition.SonTanimalar)
                            _gonderici.Tanindi(t.EnYakinEtiket, t.Mesafe, simdi);
                    }

                    kamera.GoruntuAyarla(frame, _recognition.SonYuzler);

                    int taninan = _recognition.SonTanimalar.Count;
                    lblYuzBilgi.Text = count == 0 ? "Karede yüz yok"
                        : count + " yüz" + (chkRecognize.Acik ? " · " + taninan + " tanındı" : "");
                }
            }
            catch (Exception ex)
            {
                StopCamera();
                _ = Mesaj.Goster(this, "Görüntü işlenirken hata: " + ex.Message, "Hata", MesajTuru.Hata);
            }
        }

        // ---------------------------------------------------------------- eğitim ve öğrenciler

        private async void BtnTrain_Click(object sender, EventArgs e)
        {
            try
            {
                if (_recognition.Classifier.Train())
                {
                    SetStatus("Eğitim tamam. Resim sayısı: " + _recognition.Classifier.FaceCount +
                              "\nKişiler: " + string.Join(", ", _recognition.Classifier.Names));
                    KayitliYuzGoster();
                    chkRecognize.Acik = true;
                }
                else
                    SetStatus("Eğitilecek yüz resmi yok. Önce 'Öğrenciler' ekranından öğrenci kaydedin.");
            }
            catch (Exception ex)
            {
                await Mesaj.Goster(_ayarlar ?? this, "Eğitim hatası: " + ex.Message, "Hata", MesajTuru.Hata);
            }
        }

        private async void BtnOgrenciKaydi_Click(object sender, EventArgs e)
        {
            if (_capture != null) StopCamera(); // iki pencere aynı kamerayı açamaz

            // Liste ekranından yeni kayıt da silme de yapılır
            await new OgrenciListesiPenceresi(_recognition, _ogrenciServisi).ShowDialog(this);
            await AdlariYukleAsync(); // yeni öğrencinin adı görünsün, silinen öğrencinin adı kalksın
            KayitliYuzGoster();
        }

        /// <summary>Öğrenci no → ad soyad listesini kayıt dosyasından yeniden okur.</summary>
        private async Task AdlariYukleAsync()
        {
            var adlar = new Dictionary<string, string>();
            try
            {
                foreach (var o in _ogrenciServisi.Listele())
                    if (!string.IsNullOrWhiteSpace(o.OgrenciNo) && !string.IsNullOrWhiteSpace(o.AdSoyad))
                        adlar[o.OgrenciNo.Trim()] = o.AdSoyad.Trim();
            }
            catch (InvalidOperationException ex)
            {
                // Kayıt dosyası bozuksa tanıma yine çalışır, adlar yerine numara görünür
                await Mesaj.Goster(this, ex.Message + "\nTanımada ad yerine öğrenci numarası gösterilecek.", "Uyarı", MesajTuru.Uyari);
            }
            _adlar = adlar;
        }

        /// <summary>Alt durum çubuğuna yazar (tek satır: satır sonları " · " olur).</summary>
        private void SetStatus(string text)
        {
            durumCubugu.Sol.Text = (text ?? "").Replace("\n", "  ·  ");
        }

        private void KayitliYuzGoster()
        {
            if (_recognition == null) return;
            durumCubugu.Sag.Text = "Kayıtlı yüz resmi: " + _recognition.Classifier.FaceCount +
                                   " · Kişi: " + _recognition.Classifier.Names.Count;
        }

        private void AnaPencere_Closing(object sender, WindowClosingEventArgs e)
        {
            // Gönderilmemiş işler diskte (GidenKutusu) kalır, bir sonraki açılışta gönderilir
            _kapaniyor = true;
            StopCamera();
            gonderimTimer.Stop();
            oturumTimer.Stop();
            durumTimer.Stop();
            _ayarlar?.Close();
            _recognition?.Dispose();
            _istemci?.Dispose();
        }
    }
}
