using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Öğrencinin gireceği dersleri seçtiren bölüm (kayıt ekranında ve öğrenci listesindeki "Derslere Ekle"de).
    /// Dersler sunucudan alınır. Öğrencinin zaten kayıtlı olduğu dersler işaretli gelir ve kaldırılamaz:
    /// dersten çıkarma öğretmenin işidir (panel).
    /// </summary>
    public class DersSecimPaneli : UserControl
    {
        private readonly Label lblBaslik = new Label();
        private readonly CheckedListBox lstDersler = new CheckedListBox();
        private readonly Label lblDurum = new Label();
        private readonly Button btnYenile = new Button();

        private SunuculuOgrenciServisi _servis;
        private string _ogrenciNo;
        private bool _yukleniyor;

        public DersSecimPaneli()
        {
            lblBaslik.Text = "Dersler";
            lblBaslik.Font = new Font(Font, FontStyle.Bold);
            lblBaslik.Dock = DockStyle.Top;
            lblBaslik.Height = 22;

            lstDersler.Dock = DockStyle.Fill;
            lstDersler.CheckOnClick = true;
            lstDersler.IntegralHeight = false;
            lstDersler.ItemCheck += (s, e) =>
            {
                // Zaten kayıtlı olduğu dersten burada çıkarılamaz
                if (lstDersler.Items[e.Index] is Secenek sec && sec.Kayitli) e.NewValue = CheckState.Checked;
            };

            lblDurum.Dock = DockStyle.Bottom;
            lblDurum.Height = 48;
            lblDurum.ForeColor = SystemColors.GrayText;

            btnYenile.Text = "Dersleri Yenile";
            btnYenile.Dock = DockStyle.Bottom;
            btnYenile.Height = 28;
            btnYenile.Click += async (s, e) => await YukleAsync();

            Controls.Add(lstDersler);
            Controls.Add(lblBaslik);
            Controls.Add(btnYenile);
            Controls.Add(lblDurum);
        }

        public string Baslik
        {
            get => lblBaslik.Text;
            set => lblBaslik.Text = value;
        }

        /// <summary>Kayıtlı olmadığı halde işaretlenen dersler (eklenecekler).</summary>
        public IReadOnlyList<DersOzeti> YeniSecilenler =>
            lstDersler.CheckedItems.OfType<Secenek>().Where(s => !s.Kayitli).Select(s => s.Ders).ToList();

        /// <summary>Dersleri yükler. <paramref name="ogrenciNo"/> verilirse öğrencinin kayıtlı olduğu dersler işaretlenir.</summary>
        public Task BaslatAsync(IOgrenciServisi servis, string ogrenciNo)
        {
            _servis = servis as SunuculuOgrenciServisi;
            _ogrenciNo = ogrenciNo?.Trim();
            return YukleAsync();
        }

        private async Task YukleAsync()
        {
            if (_yukleniyor) return;
            var istemci = _servis?.Istemci;
            if (istemci == null)
            {
                lstDersler.Items.Clear();
                lblDurum.Text = "Sunucu ayarı yok; ders seçilemiyor. Öğretmen panelden derse ekleyebilir.";
                btnYenile.Enabled = false;
                return;
            }

            _yukleniyor = true;
            btnYenile.Enabled = false;
            lblDurum.Text = "Dersler alınıyor...";
            // Yeniden yüklemede kullanıcının işaretledikleri korunsun
            var oncekiSecim = new HashSet<int>(YeniSecilenler.Select(d => d.Id));
            try
            {
                var dersler = await istemci.DersleriGetirAsync();
                var kayitli = new HashSet<int>();
                if (!string.IsNullOrEmpty(_ogrenciNo))
                {
                    var listeler = await Task.WhenAll(dersler.Select(async d =>
                        (d.Id, ogrenciler: await istemci.DersOgrencileriniGetirAsync(d.Id))));
                    foreach (var (id, ogrenciler) in listeler)
                        if (ogrenciler.Any(o => o.OgrenciNo == _ogrenciNo)) kayitli.Add(id);
                    foreach (var id in _servis.BekleyenDersler(_ogrenciNo)) oncekiSecim.Add(id);
                }

                lstDersler.BeginUpdate();
                lstDersler.Items.Clear();
                foreach (var d in dersler.OrderBy(d => d.Kod, StringComparer.Ordinal))
                {
                    bool k = kayitli.Contains(d.Id);
                    lstDersler.Items.Add(new Secenek(d, k), k || oncekiSecim.Contains(d.Id));
                }
                lstDersler.EndUpdate();

                lblDurum.Text = dersler.Count == 0
                    ? "Sunucuda ders yok."
                    : kayitli.Count > 0
                        ? "\"(kayıtlı)\" derslerden çıkarma öğretmen panelinden yapılır."
                        : "Öğrencinin gireceği dersleri işaretleyin.";
            }
            catch (InvalidOperationException ex)
            {
                lblDurum.Text = ex.Message + " Öğretmen panelden derse ekleyebilir.";
            }
            finally
            {
                _yukleniyor = false;
                btnYenile.Enabled = true;
            }
        }

        private sealed class Secenek
        {
            public Secenek(DersOzeti ders, bool kayitli) { Ders = ders; Kayitli = kayitli; }
            public DersOzeti Ders { get; }
            public bool Kayitli { get; }
            public override string ToString() => Ders + (Kayitli ? "  (kayıtlı)" : "");
        }
    }
}
