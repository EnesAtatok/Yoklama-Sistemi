using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Yoklama.Arayuz;
using Yoklama.Ortak;

namespace Yoklama.Baslatici
{
    /// <summary>
    /// Açılış penceresi: adımları sırayla yapar (derle → sunucu → kamera → öğretmen), sonra simgeye iner
    /// (Windows'ta saatin yanı, macOS'ta menü çubuğu). Kamera ve öğretmen programları kapanınca sunucuyu kapatıp çıkar.
    /// </summary>
    public class BaslaticiPenceresi : Window
    {
        private const string KameraProjesi = "WindowsFormsApp56";
        private const string OgretmenProjesi = "Yoklama.Ogretmen";
        private const string SunucuProjesi = "Yoklama.Api";

        private static readonly string SunucuAdresi = VarsayilanSunucu.Adres;

        private enum Durum { Bekliyor, Suruyor, Tamam, Atlandi, Hata }

        private sealed class Adim
        {
            public TextBlock Simge;
            public TextBlock Metin;
            public TextBlock Ayrinti;
        }

        private readonly IClassicDesktopStyleApplicationLifetime _masaustu;
        private readonly List<Adim> _adimlar = new List<Adim>();
        private readonly TextBlock lblHata = new TextBlock { Foreground = Tema.Tehlike, FontSize = Tema.YaziKucuk, TextWrapping = TextWrapping.Wrap };
        private readonly Button btnKapat = new Button { Content = "Kapat", MinWidth = 100, IsVisible = false };
        private readonly Button btnLog = new Button { Content = "Kayıtları Göster", IsVisible = false };
        private readonly DispatcherTimer _izleme = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly string _logYolu = Path.Combine(Path.GetTempPath(), "YoklamaSistemi.log");
        private readonly object _logKilidi = new object();
        private TrayIcon _tepsi;

        private string _kok;
        private Process _api;
        private readonly List<Process> _uygulamalar = new List<Process>();
        private bool _kapaniyor;

        public BaslaticiPenceresi(IClassicDesktopStyleApplicationLifetime masaustu)
        {
            _masaustu = masaustu;
            ArayuzuKur();
            Opened += async (s, e) => await BaslatAsync();
            Closing += (s, e) => HepsiniKapat();
            _izleme.Tick += (s, e) =>
            {
                _uygulamalar.RemoveAll(p => { try { return p.HasExited; } catch (InvalidOperationException) { return true; } });
                if (_uygulamalar.Count == 0) HepsiniKapat(); // kamera ve öğretmen ekranı kapandı: sunucuyu da kapat
            };
        }

        // ---------------------------------------------------------------- arayüz

        private void ArayuzuKur()
        {
            Title = "Yoklama Sistemi";
            Width = 500;
            SizeToContent = SizeToContent.Height;
            CanResize = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var simge = SimgeYukle();
            if (simge != null) Icon = simge;

            var ust = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, 0, 0, 18) };
            var yazilar = new StackPanel
            {
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = "Yoklama Sistemi", FontSize = Tema.YaziBuyukBaslik, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Sistem başlatılıyor, lütfen bekleyin...", Foreground = Tema.SolukMetin }
                }
            };
            Grid.SetColumn(yazilar, 1);
            ust.Children.Add(new Logo(44));
            ust.Children.Add(yazilar);

            var adimlar = new StackPanel { Spacing = 12 };
            string[] adlar = { "Projeler derleniyor", "Sunucu başlatılıyor", "Kamera ekranı açılıyor", "Öğretmen ekranı açılıyor" };
            foreach (var ad in adlar)
            {
                var adim = new Adim
                {
                    Simge = new TextBlock { Width = 28, FontSize = 16, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center },
                    Metin = new TextBlock { Text = ad, FontWeight = FontWeight.SemiBold },
                    Ayrinti = new TextBlock { FontSize = Tema.YaziKucuk, Foreground = Tema.SolukMetin, TextTrimming = TextTrimming.CharacterEllipsis }
                };
                var satir = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
                var metinler = new StackPanel { Margin = new Thickness(8, 0, 0, 0), Children = { adim.Metin, adim.Ayrinti } };
                Grid.SetColumn(metinler, 1);
                satir.Children.Add(adim.Simge);
                satir.Children.Add(metinler);
                adimlar.Children.Add(satir);
                _adimlar.Add(adim);
                Isaretle(_adimlar.Count - 1, Durum.Bekliyor, "");
            }

            btnLog.Click += (s, e) => DosyayiAc(_logYolu);
            btnKapat.Click += (s, e) => HepsiniKapat();
            var dugmeler = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 8, 0, 0) };
            Grid.SetColumn(btnKapat, 2);
            dugmeler.Children.Add(btnLog);
            dugmeler.Children.Add(btnKapat);

            lblHata.Margin = new Thickness(0, 14, 0, 0);
            Content = new Kart(null, new StackPanel { Children = { ust, adimlar, lblHata, dugmeler } })
            {
                Margin = new Thickness(24),
                Padding = new Thickness(24, 20)
            };
        }

        private static WindowIcon SimgeYukle()
        {
            var akis = typeof(BaslaticiPenceresi).Assembly.GetManifestResourceStream("yoklama.ico");
            return akis != null ? new WindowIcon(akis) : null;
        }

        private void Isaretle(int i, Durum durum, string ayrinti)
        {
            var a = _adimlar[i];
            switch (durum)
            {
                case Durum.Bekliyor: a.Simge.Text = "○"; a.Simge.Foreground = Tema.PasifMetin; break;
                case Durum.Suruyor: a.Simge.Text = "●"; a.Simge.Foreground = Tema.Birincil; break;
                case Durum.Tamam: a.Simge.Text = "✓"; a.Simge.Foreground = Tema.BasariKoyu; break;
                case Durum.Atlandi: a.Simge.Text = "–"; a.Simge.Foreground = Tema.SolukMetin; break;
                default: a.Simge.Text = "✗"; a.Simge.Foreground = Tema.Tehlike; break;
            }
            a.Metin.Foreground = durum == Durum.Bekliyor ? Tema.PasifMetin : Tema.Metin;
            a.Ayrinti.Text = ayrinti;
        }

        private void HataGoster(int adim, string ozet, string ayrinti)
        {
            Isaretle(adim, Durum.Hata, ayrinti);
            lblHata.Text = ozet;
            btnLog.IsVisible = true;
            btnKapat.IsVisible = true;
            Tema.BirincilYap(btnKapat);
        }

        // ---------------------------------------------------------------- adımlar

        private async Task BaslatAsync()
        {
            File.WriteAllText(_logYolu, "Yoklama Sistemi başlatıcı - " + DateTime.Now + Environment.NewLine);

            _kok = KokuBul();
            if (_kok == null)
            {
                HataGoster(0, "Proje klasörü bulunamadı.", "Yoklama.sln içeren klasör bu programın üst klasörlerinde yok.");
                return;
            }
            Log("Proje klasörü: " + _kok + " · sunucu: " + SunucuAdresi);

            bool sunucuAcik = await SunucuHazirMiAsync();
            bool kameraAcik = CalisiyorMu(KameraProjesi);
            bool ogretmenAcik = CalisiyorMu(OgretmenProjesi);

            // 1) Derleme: açık olan program derlenemez (dosyası kilitli), o yüzden atlanır
            Isaretle(0, Durum.Suruyor, "İlk açılışta birkaç dakika sürebilir...");
            var derlenecekler = new List<(string proje, bool atla)>
            {
                (SunucuProjesi, sunucuAcik),
                (KameraProjesi, kameraAcik),
                (OgretmenProjesi, ogretmenAcik)
            };
            foreach (var (proje, atla) in derlenecekler)
            {
                if (atla) continue;
                Isaretle(0, Durum.Suruyor, proje + " derleniyor...");
                var (kod, cikti) = await KomutCalistirAsync("dotnet", "build \"" + Csproj(proje) + "\" -nologo -v q", _kok);
                if (kod != 0)
                {
                    HataGoster(0, proje + " derlenemedi. Ayrıntı için kayıtlara bakın.", SonSatir(cikti));
                    return;
                }
            }
            Isaretle(0, Durum.Tamam, "Derleme tamam");

            // 2) Sunucu
            if (sunucuAcik)
            {
                Isaretle(1, Durum.Atlandi, "Sunucu zaten çalışıyor (" + SunucuAdresi + ")");
            }
            else
            {
                Isaretle(1, Durum.Suruyor, SunucuAdresi + " bekleniyor...");
                // Adres komut satırından verilir: macOS'ta port 5000 değil 5080 (bkz. VarsayilanSunucu)
                _api = ArkaPlandaBaslat("dotnet",
                    "run --no-build --launch-profile http --project \"" + Csproj(SunucuProjesi) + "\" -- --urls " + SunucuAdresi,
                    Path.Combine(_kok, SunucuProjesi));
                if (!await SunucuyuBekleAsync(TimeSpan.FromSeconds(60)))
                {
                    HataGoster(1, "Sunucu 60 saniyede açılmadı. " + VarsayilanSunucu.Port + " portu başka programda olabilir.",
                        "Ayrıntı için kayıtlara bakın.");
                    return;
                }
                Isaretle(1, Durum.Tamam, SunucuAdresi + " hazır");
            }

            // 3-4) Kamera ve öğretmen ekranları
            if (!await UygulamaAdimiAsync(2, KameraProjesi, "Kamera", kameraAcik)) return;
            if (!await UygulamaAdimiAsync(3, OgretmenProjesi, "Öğretmen", ogretmenAcik)) return;

            // Hepsi açıldı: simgeye in
            await Task.Delay(700);
            TepsiyiKur();
            Hide();
            _izleme.Start();
        }

        private async Task<bool> UygulamaAdimiAsync(int adim, string proje, string ad, bool zatenAcik)
        {
            if (zatenAcik)
            {
                Isaretle(adim, Durum.Atlandi, ad + " ekranı zaten açık");
                return true;
            }
            Isaretle(adim, Durum.Suruyor, "");
            var p = UygulamaAc(proje, ad);
            if (p == null)
            {
                HataGoster(adim, ad + " ekranı açılamadı.", "Derlenmiş program dosyası bulunamadı.");
                return false;
            }
            await Task.Delay(400);
            Isaretle(adim, Durum.Tamam, "Açıldı");
            return true;
        }

        private Process UygulamaAc(string proje, string ad)
        {
            string program = ProgramBul(proje);
            if (program == null) return null;
            try
            {
                var p = Process.Start(new ProcessStartInfo(program) { WorkingDirectory = Path.GetDirectoryName(program), UseShellExecute = false });
                if (p != null) _uygulamalar.Add(p);
                Log(ad + " açıldı: " + program);
                return p;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                Log(ad + " açılamadı: " + ex.Message);
                return null;
            }
        }

        /// <summary>Saatin yanındaki (macOS'ta menü çubuğundaki) simge ve menüsü.</summary>
        private void TepsiyiKur()
        {
            var menu = new NativeMenu();
            menu.Add(MenuOgesi("Kamera ekranını aç", () => UygulamaAc(KameraProjesi, "Kamera")));
            menu.Add(MenuOgesi("Öğretmen ekranını aç", () => UygulamaAc(OgretmenProjesi, "Öğretmen")));
            menu.Add(MenuOgesi("Web paneli aç (tarayıcı)", () => DosyayiAc(SunucuAdresi)));
            menu.Add(new NativeMenuItemSeparator());
            menu.Add(MenuOgesi("Kayıtları göster", () => DosyayiAc(_logYolu)));
            menu.Add(MenuOgesi("Hepsini kapat", HepsiniKapat));

            _tepsi = new TrayIcon { Icon = Icon, ToolTipText = "Yoklama Sistemi çalışıyor", Menu = menu, IsVisible = true };
            TrayIcon.SetIcons(Application.Current, new TrayIcons { _tepsi });
        }

        private static NativeMenuItem MenuOgesi(string baslik, Action is_)
        {
            var oge = new NativeMenuItem(baslik);
            oge.Click += (s, e) => is_();
            return oge;
        }

        // ---------------------------------------------------------------- kapanış

        /// <summary>Kamera ve öğretmen ekranlarını düzgünce kapatır (kamera kuyruğu diske yazsın diye), sonra sunucuyu.</summary>
        private void HepsiniKapat()
        {
            if (_kapaniyor) return;
            _kapaniyor = true;
            _izleme.Stop();
            if (_tepsi != null) _tepsi.IsVisible = false;

            foreach (var p in _uygulamalar)
            {
                try
                {
                    if (p.HasExited) continue;
                    KibarcaKapat(p);
                    if (!p.WaitForExit(5000)) p.Kill(true);
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { }
            }

            // Yalnızca bizim açtığımız sunucu kapatılır
            try
            {
                if (_api != null && !_api.HasExited) _api.Kill(true);
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception) { }
            Log("Kapatıldı.");
            _tepsi?.Dispose();
            _masaustu.Shutdown();
        }

        /// <summary>Windows'ta pencereye "kapan" mesajı, macOS'ta SIGTERM: program kendi kapanış işlerini yapar.</summary>
        private static void KibarcaKapat(Process p)
        {
            if (OperatingSystem.IsWindows())
            {
                p.CloseMainWindow();
                return;
            }
            using (var kill = Process.Start(new ProcessStartInfo("kill", "-TERM " + p.Id) { UseShellExecute = false }))
                kill?.WaitForExit(2000);
        }

        // ---------------------------------------------------------------- yardımcılar

        /// <summary>Yoklama.sln'yi bu programın klasöründen yukarı doğru arar.</summary>
        private static string KokuBul()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null)
            {
                if (File.Exists(Path.Combine(d.FullName, "Yoklama.sln"))) return d.FullName;
                d = d.Parent;
            }
            return null;
        }

        private string Csproj(string proje) => Path.Combine(_kok, proje, proje + ".csproj");

        /// <summary>
        /// Projenin derlenmiş program dosyası (bin altında en yeni olan): Windows'ta "{proje}.exe",
        /// macOS'ta uzantısız "{proje}" (yanında aynı adlı .dll bulunan).
        /// </summary>
        private string ProgramBul(string proje)
        {
            string bin = Path.Combine(_kok, proje, "bin");
            if (!Directory.Exists(bin)) return null;
            string ad = OperatingSystem.IsWindows() ? proje + ".exe" : proje;
            return Directory.GetFiles(bin, ad, SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "ref" + Path.DirectorySeparatorChar))
                .Where(f => File.Exists(Path.Combine(Path.GetDirectoryName(f), proje + ".dll")))
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                .FirstOrDefault();
        }

        /// <summary>
        /// Program çalışıyor mu? macOS süreç adını 15 karaktere kısaltabilir ("WindowsFormsApp56" → "WindowsFormsApp"),
        /// o yüzden kısaltılmış ad da kabul edilir.
        /// </summary>
        private static bool CalisiyorMu(string surecAdi)
        {
            bool var = false;
            foreach (var p in Process.GetProcesses())
            {
                string ad = p.ProcessName;
                if (ad == surecAdi || (ad.Length >= 15 && surecAdi.StartsWith(ad, StringComparison.Ordinal))) var = true;
                p.Dispose();
            }
            return var;
        }

        private static async Task<bool> SunucuHazirMiAsync()
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) })
            {
                try
                {
                    // Bizim sunucumuz /api/dersler'e (girişsiz) 401 döner. Başka bir program (ör. macOS'ta
                    // AirPlay) aynı portta 403 ya da başka bir şey döndürür: o "sunucu açık" sayılmaz.
                    using (var y = await http.GetAsync(SunucuAdresi + "/api/dersler"))
                        return y.StatusCode == System.Net.HttpStatusCode.Unauthorized || y.IsSuccessStatusCode;
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
                {
                    return false;
                }
            }
        }

        private async Task<bool> SunucuyuBekleAsync(TimeSpan sure)
        {
            var bitis = DateTime.Now + sure;
            while (DateTime.Now < bitis)
            {
                if (_api != null && _api.HasExited) return false;
                if (await SunucuHazirMiAsync()) return true;
                await Task.Delay(700);
            }
            return false;
        }

        /// <summary>Pencere açmadan çalışıp biten komut (derleme). Çıktı kayıt dosyasına da yazılır.</summary>
        private async Task<(int kod, string cikti)> KomutCalistirAsync(string dosya, string argumanlar, string klasor)
        {
            var cikti = new StringBuilder();
            var p = ArkaPlandaBaslat(dosya, argumanlar, klasor, satir => { lock (cikti) cikti.AppendLine(satir); });
            await p.WaitForExitAsync();
            int kod = p.ExitCode;
            p.Dispose();
            lock (cikti) return (kod, cikti.ToString());
        }

        /// <summary>Komutu pencere açmadan başlatır; çıktısını kayıt dosyasına yazar.</summary>
        private Process ArkaPlandaBaslat(string dosya, string argumanlar, string klasor, Action<string> satirGeldi = null)
        {
            Log("> " + dosya + " " + argumanlar);
            var psi = new ProcessStartInfo(dosya, argumanlar)
            {
                WorkingDirectory = klasor,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            var p = new Process { StartInfo = psi };
            DataReceivedEventHandler isle = (s, e) =>
            {
                if (e.Data == null) return;
                Log(e.Data);
                satirGeldi?.Invoke(e.Data);
            };
            p.OutputDataReceived += isle;
            p.ErrorDataReceived += isle;
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return p;
        }

        private void Log(string satir)
        {
            lock (_logKilidi)
            {
                try { File.AppendAllText(_logYolu, satir + Environment.NewLine); }
                catch (IOException) { }
            }
        }

        private static string SonSatir(string cikti)
        {
            var satirlar = cikti.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var hata = satirlar.LastOrDefault(s => s.Contains("error"));
            return hata ?? satirlar.LastOrDefault() ?? "";
        }

        /// <summary>Dosyayı ya da adresi varsayılan programla açar (Windows'ta kabuk, macOS'ta "open").</summary>
        private static void DosyayiAc(string yol)
        {
            try { Process.Start(new ProcessStartInfo(yol) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { }
        }
    }
}
