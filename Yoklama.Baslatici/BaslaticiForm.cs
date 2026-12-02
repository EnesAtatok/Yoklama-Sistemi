using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WindowsFormsApp56;

namespace Yoklama.Baslatici
{
    /// <summary>
    /// Açılış penceresi: adımları sırayla yapar (derle → sunucu → kamera → öğretmen), sonra saatin yanındaki
    /// simgeye iner. Kamera ve öğretmen programları kapanınca sunucuyu kapatıp çıkar.
    /// </summary>
    public class BaslaticiForm : Form
    {
        private const string SunucuAdresi = "http://localhost:5000";

        private enum Durum { Bekliyor, Suruyor, Tamam, Atlandi, Hata }

        private sealed class Adim
        {
            public Label Simge;
            public Label Metin;
            public Label Ayrinti;
        }

        private readonly List<Adim> _adimlar = new List<Adim>();
        private readonly Label lblHata = new Label();
        private readonly Button btnKapat = new Button();
        private readonly Button btnLog = new Button();
        private readonly NotifyIcon _tepsi = new NotifyIcon();
        private readonly Timer _izleme = new Timer { Interval = 2000 };
        private readonly string _logYolu = Path.Combine(Path.GetTempPath(), "YoklamaSistemi.log");
        private readonly object _logKilidi = new object();

        private string _kok;
        private Process _api;
        private readonly List<Process> _uygulamalar = new List<Process>();
        private bool _kapaniyor;

        public BaslaticiForm()
        {
            ArayuzuKur();
            Shown += async (s, e) => await BaslatAsync();
            FormClosing += (s, e) => HepsiniKapat();
        }

        // ---------------------------------------------------------------- arayüz

        private void ArayuzuKur()
        {
            Text = "Yoklama Sistemi";
            Font = Tema.YaziNormal;
            ClientSize = new Size(480, 400);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Icon = SimgeYukle();

            var kart = new Kart { Location = new Point(24, 24), Size = new Size(432, 352) };

            var logo = new Logo { Location = new Point(24, 22), Size = new Size(44, 44) };
            var lblBaslik = new Label
            {
                Text = "Yoklama Sistemi",
                Font = new Font("Segoe UI Semibold", 15F),
                Location = new Point(78, 20),
                AutoSize = true
            };
            var lblAlt = new Label
            {
                Text = "Sistem başlatılıyor, lütfen bekleyin...",
                ForeColor = Tema.SolukMetin,
                Location = new Point(80, 48),
                AutoSize = true
            };
            kart.Controls.AddRange(new Control[] { logo, lblBaslik, lblAlt });

            string[] adlar =
            {
                "Projeler derleniyor",
                "Sunucu başlatılıyor",
                "Kamera ekranı açılıyor",
                "Öğretmen ekranı açılıyor"
            };
            int y = 92;
            foreach (var ad in adlar)
            {
                var adim = new Adim
                {
                    Simge = new Label { Location = new Point(24, y), Size = new Size(28, 28), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI Semibold", 12F) },
                    Metin = new Label { Text = ad, Location = new Point(58, y + 1), AutoSize = true, Font = Tema.YaziKalin },
                    Ayrinti = new Label { Location = new Point(58, y + 21), Size = new Size(356, 18), Font = Tema.YaziKucuk, ForeColor = Tema.SolukMetin, AutoEllipsis = true }
                };
                kart.Controls.AddRange(new Control[] { adim.Simge, adim.Metin, adim.Ayrinti });
                _adimlar.Add(adim);
                Isaretle(_adimlar.Count - 1, Durum.Bekliyor, "");
                y += 48;
            }

            lblHata.Location = new Point(24, 282);
            lblHata.Size = new Size(384, 20);
            lblHata.ForeColor = Tema.TehlikeRenk;
            lblHata.Font = Tema.YaziKucuk;

            btnLog.Text = "Kayıtları Göster";
            btnLog.Location = new Point(24, 302);
            btnLog.Size = new Size(140, 34);
            btnLog.Visible = false;
            btnLog.Click += (s, e) => DosyayiAc(_logYolu);

            btnKapat.Text = "Kapat";
            btnKapat.Location = new Point(308, 302);
            btnKapat.Size = new Size(100, 34);
            btnKapat.Visible = false;
            btnKapat.Click += (s, e) => Close();

            kart.Controls.AddRange(new Control[] { lblHata, btnLog, btnKapat });
            Controls.Add(kart);
            Tema.Uygula(this);

            _tepsi.Icon = Icon;
            _tepsi.Text = "Yoklama Sistemi";
            var menu = new ContextMenuStrip();
            menu.Items.Add("Kamera ekranını aç", null, (s, e) => UygulamaAc("WindowsFormsApp56", "Kamera"));
            menu.Items.Add("Öğretmen ekranını aç", null, (s, e) => UygulamaAc("Yoklama.Ogretmen", "Öğretmen"));
            menu.Items.Add("Web paneli aç (tarayıcı)", null, (s, e) => DosyayiAc(SunucuAdresi));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Kayıtları göster", null, (s, e) => DosyayiAc(_logYolu));
            menu.Items.Add("Hepsini kapat", null, (s, e) => Close());
            _tepsi.ContextMenuStrip = menu;

            _izleme.Tick += (s, e) =>
            {
                _uygulamalar.RemoveAll(p => { try { return p.HasExited; } catch (InvalidOperationException) { return true; } });
                if (_uygulamalar.Count == 0) Close(); // kamera ve öğretmen ekranı kapandı: sunucuyu da kapat
            };
        }

        private static Icon SimgeYukle()
        {
            using (var akis = typeof(BaslaticiForm).Assembly.GetManifestResourceStream("yoklama.ico"))
                return akis != null ? new Icon(akis) : SystemIcons.Application;
        }

        private void Isaretle(int i, Durum durum, string ayrinti)
        {
            var a = _adimlar[i];
            switch (durum)
            {
                case Durum.Bekliyor: a.Simge.Text = "○"; a.Simge.ForeColor = Tema.PasifMetin; break;
                case Durum.Suruyor: a.Simge.Text = "●"; a.Simge.ForeColor = Tema.BirincilRenk; break;
                case Durum.Tamam: a.Simge.Text = "✓"; a.Simge.ForeColor = Color.FromArgb(22, 163, 74); break;
                case Durum.Atlandi: a.Simge.Text = "–"; a.Simge.ForeColor = Tema.SolukMetin; break;
                default: a.Simge.Text = "✗"; a.Simge.ForeColor = Tema.TehlikeRenk; break;
            }
            a.Metin.ForeColor = durum == Durum.Bekliyor ? Tema.PasifMetin : Tema.Metin;
            a.Ayrinti.Text = ayrinti;
        }

        private void HataGoster(int adim, string ozet, string ayrinti)
        {
            Isaretle(adim, Durum.Hata, ayrinti);
            lblHata.Text = ozet;
            btnLog.Visible = true;
            btnKapat.Visible = true;
            Tema.Ikincil(btnLog);
            Tema.Birincil(btnKapat);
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
            Log("Proje klasörü: " + _kok);

            bool sunucuAcik = await SunucuHazirMiAsync();
            bool kameraAcik = CalisiyorMu("WindowsFormsApp56");
            bool ogretmenAcik = CalisiyorMu("Yoklama.Ogretmen");

            // 1) Derleme: açık olan program derlenemez (dosyası kilitli), o yüzden atlanır
            Isaretle(0, Durum.Suruyor, "İlk açılışta biraz sürebilir...");
            var derlenecekler = new List<(string proje, bool atla)>
            {
                ("Yoklama.Api", sunucuAcik),
                ("WindowsFormsApp56", kameraAcik),
                ("Yoklama.Ogretmen", ogretmenAcik)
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
                _api = ArkaPlandaBaslat("dotnet", "run --no-build --launch-profile http --project \"" + Csproj("Yoklama.Api") + "\"",
                    Path.Combine(_kok, "Yoklama.Api"));
                if (!await SunucuyuBekleAsync(TimeSpan.FromSeconds(60)))
                {
                    HataGoster(1, "Sunucu 60 saniyede açılmadı. 5000 portu başka programda olabilir.", "Ayrıntı için kayıtlara bakın.");
                    return;
                }
                Isaretle(1, Durum.Tamam, SunucuAdresi + " hazır");
            }

            // 3-4) Kamera ve öğretmen ekranları
            if (!await UygulamaAdimiAsync(2, "WindowsFormsApp56", "Kamera", kameraAcik)) return;
            if (!await UygulamaAdimiAsync(3, "Yoklama.Ogretmen", "Öğretmen", ogretmenAcik)) return;

            // Hepsi açıldı: saatin yanına in
            await Task.Delay(700);
            _tepsi.Visible = true;
            _tepsi.ShowBalloonTip(4000, "Yoklama Sistemi çalışıyor",
                "Kamera ve öğretmen ekranı açık. İkisi de kapanınca sunucu da kapanır.", ToolTipIcon.Info);
            Hide();
            ShowInTaskbar = false;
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
                HataGoster(adim, ad + " ekranı açılamadı.", "Derlenmiş .exe dosyası bulunamadı.");
                return false;
            }
            await Task.Delay(400);
            Isaretle(adim, Durum.Tamam, "Açıldı");
            return true;
        }

        private Process UygulamaAc(string proje, string ad)
        {
            string exe = ExeBul(proje);
            if (exe == null) return null;
            try
            {
                var p = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false });
                if (p != null) _uygulamalar.Add(p);
                Log(ad + " açıldı: " + exe);
                return p;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                Log(ad + " açılamadı: " + ex.Message);
                return null;
            }
        }

        // ---------------------------------------------------------------- kapanış

        /// <summary>Kamera ve öğretmen ekranlarını düzgünce kapatır (kamera kuyruğu diske yazsın diye), sonra sunucuyu.</summary>
        private void HepsiniKapat()
        {
            if (_kapaniyor) return;
            _kapaniyor = true;
            _izleme.Stop();
            _tepsi.Visible = false;

            foreach (var p in _uygulamalar)
            {
                try
                {
                    if (p.HasExited) continue;
                    p.CloseMainWindow();
                    if (!p.WaitForExit(5000)) p.Kill(true);
                }
                catch (InvalidOperationException) { }
            }

            // Yalnızca bizim açtığımız sunucu kapatılır
            try
            {
                if (_api != null && !_api.HasExited) _api.Kill(true);
            }
            catch (InvalidOperationException) { }
            Log("Kapatıldı.");
            _tepsi.Dispose();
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

        /// <summary>Projenin derlenmiş .exe'si (bin altında en yeni olan).</summary>
        private string ExeBul(string proje)
        {
            string bin = Path.Combine(_kok, proje, "bin");
            if (!Directory.Exists(bin)) return null;
            return Directory.GetFiles(bin, proje + ".exe", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "ref" + Path.DirectorySeparatorChar))
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                .FirstOrDefault();
        }

        private static bool CalisiyorMu(string surecAdi)
        {
            var surecler = Process.GetProcessesByName(surecAdi);
            foreach (var p in surecler) p.Dispose();
            return surecler.Length > 0;
        }

        private static async Task<bool> SunucuHazirMiAsync()
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) })
            {
                try
                {
                    // Herhangi bir yanıt (401 dahil) sunucunun ayakta olduğunu gösterir
                    using (await http.GetAsync(SunucuAdresi + "/api/dersler")) return true;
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

        /// <summary>Gizli pencerede çalışıp biten komut (derleme). Çıktı kayıt dosyasına da yazılır.</summary>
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

        private static void DosyayiAc(string yol)
        {
            try { Process.Start(new ProcessStartInfo(yol) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException) { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _izleme.Dispose();
                _tepsi.Dispose();
                _api?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
