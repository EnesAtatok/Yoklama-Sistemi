using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace WindowsFormsApp56
{
    /// <summary>Çizim yardımcıları.</summary>
    internal static class Cizim
    {
        public static GraphicsPath Yuvarlak(RectangleF r, float yaricap)
        {
            var yol = new GraphicsPath();
            float d = Math.Min(yaricap * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { yol.AddRectangle(r); return yol; }
            yol.AddArc(r.X, r.Y, d, d, 180, 90);
            yol.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            yol.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            yol.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            yol.CloseFigure();
            return yol;
        }

        public static void Hazirla(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        /// <summary>Yazıyı verilen renkte, ortalanmış ya da sola dayalı çizer.</summary>
        public static void Yazi(Graphics g, string metin, Font yazi, Color renk, RectangleF alan,
            StringAlignment yatay = StringAlignment.Near, StringAlignment dikey = StringAlignment.Center)
        {
            using (var f = new StringFormat { Alignment = yatay, LineAlignment = dikey, Trimming = StringTrimming.EllipsisCharacter })
            using (var b = new SolidBrush(renk))
            {
                f.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(metin ?? "", yazi, b, alan, f);
            }
        }
    }

    /// <summary>Beyaz, yuvarlak köşeli, ince kenarlı kart. İsteğe bağlı küçük başlık sol üstte çizilir.</summary>
    public class Kart : Panel
    {
        private string _baslik;

        public Kart()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Tema.ArkaPlan; // köşelerin dışında görünen renk
        }

        public string Baslik
        {
            get => _baslik;
            set { _baslik = value; Invalidate(); }
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            // Kartın içindekiler kartın beyaz zeminini alsın (kartın kendi BackColor'u köşelerin dışı için)
            var c = e.Control;
            if (!(c is Button || c is ComboBox || c is NumericUpDown || c is TextBoxBase)) c.BackColor = Tema.Kart;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Cizim.Hazirla(g);
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var yol = Cizim.Yuvarlak(r, 12))
            using (var dolgu = new SolidBrush(Tema.Kart))
            using (var kalem = new Pen(Tema.KartKenar))
            {
                g.FillPath(dolgu, yol);
                g.DrawPath(kalem, yol);
            }
            if (!string.IsNullOrEmpty(_baslik))
                Cizim.Yazi(g, _baslik, Tema.YaziKucuk, Tema.SolukMetin, new RectangleF(14, 8, Width - 28, 18));
            base.OnPaint(e);
        }
    }

    /// <summary>Hap biçimli durum rozeti: renkli nokta + yazı. Genişliği yazıya göre kendini ayarlar.</summary>
    public class Rozet : Control
    {
        private Color _arka = Color.FromArgb(241, 245, 249);
        private Color _yazi = Color.FromArgb(51, 65, 85);
        private Color? _nokta;

        public Rozet()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = Tema.YaziKucukKalin;
            Height = 26;
        }

        /// <summary>Rozeti günceller ve genişliğini yazıya göre yeniden hesaplar.</summary>
        public void Ayarla(string metin, Color arka, Color yazi, Color? nokta)
        {
            Text = metin;
            _arka = arka;
            _yazi = yazi;
            _nokta = nokta;
            var boyut = TextRenderer.MeasureText(metin, Font);
            Width = boyut.Width + (_nokta.HasValue ? 32 : 20);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Cizim.Hazirla(g);
            g.Clear(BackColor);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var yol = Cizim.Yuvarlak(r, Height / 2f))
            using (var b = new SolidBrush(_arka))
                g.FillPath(b, yol);

            float x = 10;
            if (_nokta.HasValue)
            {
                using (var b = new SolidBrush(_nokta.Value))
                    g.FillEllipse(b, x, Height / 2f - 4, 8, 8);
                x += 14;
            }
            Cizim.Yazi(g, Text, Font, _yazi, new RectangleF(x, 0, Width - x - 6, Height));
        }
    }

    /// <summary>
    /// Açma/kapama anahtarı. CheckBox'tan türer (Checked / CheckedChanged aynı çalışır);
    /// yazı solda, anahtar sağda çizilir.
    /// </summary>
    public class AnahtarDugme : CheckBox
    {
        public AnahtarDugme()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            Height = 28;
            Font = Tema.YaziKalin;
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Cizim.Hazirla(g);
            g.Clear(BackColor);

            const int en = 40, boy = 22;
            var iz = new RectangleF(Width - en - 1, (Height - boy) / 2f, en, boy);
            Color izRengi = !Enabled ? Tema.PasifArka : Checked ? Tema.BirincilRenk : Tema.Kenar;
            using (var yol = Cizim.Yuvarlak(iz, boy / 2f))
            using (var b = new SolidBrush(izRengi))
                g.FillPath(b, yol);

            float topX = Checked ? iz.Right - boy + 3 : iz.X + 3;
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, topX, iz.Y + 3, boy - 6, boy - 6);

            Cizim.Yazi(g, Text, Font, Enabled ? Tema.Metin : Tema.PasifMetin,
                new RectangleF(0, 0, Width - en - 8, Height));

            if (Focused && ShowFocusCues)
                using (var k = new Pen(Tema.BirincilRenk) { DashStyle = DashStyle.Dot })
                    g.DrawRectangle(k, 0, 0, Width - 1, Height - 1);
        }
    }

    /// <summary>Yuvarlak uçlu ince ilerleme çubuğu (0..1).</summary>
    public class IlerlemeCubugu : Control
    {
        private double _oran;

        public IlerlemeCubugu()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 8;
        }

        public double Oran
        {
            get => _oran;
            set { _oran = Math.Max(0, Math.Min(1, value)); Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Cizim.Hazirla(g);
            g.Clear(BackColor);
            var iz = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var yol = Cizim.Yuvarlak(iz, Height / 2f))
            using (var b = new SolidBrush(Tema.PasifArka))
                g.FillPath(b, yol);
            if (_oran <= 0) return;
            var dolu = new RectangleF(0, 0, Math.Max(Height, (float)(_oran * (Width - 1))), Height - 1);
            using (var yol = Cizim.Yuvarlak(dolu, Height / 2f))
            using (var b = new SolidBrush(Tema.BasariRenk))
                g.FillPath(b, yol);
        }
    }

    /// <summary>Kare üzerinde çizilecek yüz: kutu, etiket ve tanınma durumu.</summary>
    public class YuzCizimi
    {
        public YuzCizimi(Rectangle kutu, string etiket, bool? tanindi)
        {
            Kutu = kutu;
            Etiket = etiket;
            Tanindi = tanindi;
        }

        public Rectangle Kutu { get; }

        /// <summary>Yüzün altındaki etiket; null ise etiket çizilmez (tanıma kapalı).</summary>
        public string Etiket { get; }

        /// <summary>true: tanındı (yeşil), false: tanınmadı (kırmızı), null: tanıma kapalı (beyaz).</summary>
        public bool? Tanindi { get; }
    }

    /// <summary>
    /// Kamera görüntüsü ve üstündeki çizimler: köşeli yüz çerçevesi, isim etiketi, "Canlı" rozeti,
    /// sağ üst bilgi ve yoklama bildirimi. Türkçe harfler Windows çizimiyle doğru görünür.
    /// </summary>
    public class KameraGoruntusu : Control
    {
        private Bitmap _goruntu;
        private readonly List<YuzCizimi> _yuzler = new List<YuzCizimi>();
        private readonly Timer _bildirimSayaci = new Timer { Interval = 3000 };
        private string _bildirimBaslik, _bildirimAlt;
        private bool _bildirimBasarili;
        private bool _canli;
        private string _sagUst;

        public KameraGoruntusu()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Tema.ArkaPlan;
            _bildirimSayaci.Tick += (s, e) =>
            {
                _bildirimSayaci.Stop();
                _bildirimBaslik = null;
                Invalidate();
            };
        }

        public bool Canli
        {
            get => _canli;
            set { _canli = value; Invalidate(); }
        }

        /// <summary>Sağ üstteki küçük bilgi (ör. "LBPH · eşik 80").</summary>
        public string SagUstBilgi
        {
            get => _sagUst;
            set { _sagUst = value; Invalidate(); }
        }

        /// <summary>Yeni kareyi gösterir. Bitmap'in sahipliği bu kontrole geçer (eskisi dispose edilir).</summary>
        public void GoruntuAyarla(Bitmap goruntu, IEnumerable<YuzCizimi> yuzler)
        {
            var eski = _goruntu;
            _goruntu = goruntu;
            eski?.Dispose();
            _yuzler.Clear();
            if (yuzler != null) _yuzler.AddRange(yuzler);
            Invalidate();
        }

        public void Temizle()
        {
            var eski = _goruntu;
            _goruntu = null;
            eski?.Dispose();
            _yuzler.Clear();
            Invalidate();
        }

        /// <summary>Görüntünün altında 3 saniye kalan bildirim (yeşil: başarılı, kırmızı: ret).</summary>
        public void BildirimGoster(string baslik, string alt, bool basarili)
        {
            _bildirimBaslik = baslik;
            _bildirimAlt = alt;
            _bildirimBasarili = basarili;
            _bildirimSayaci.Stop();
            _bildirimSayaci.Start();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _bildirimSayaci.Dispose();
                _goruntu?.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Cizim.Hazirla(g);
            g.Clear(BackColor);

            var alan = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var yol = Cizim.Yuvarlak(alan, 14))
            {
                using (var b = new SolidBrush(Tema.KameraZemin))
                    g.FillPath(b, yol);
                g.SetClip(yol);

                if (_goruntu == null)
                {
                    Cizim.Yazi(g, "Kamera kapalı", Tema.YaziBaslik, Color.FromArgb(148, 163, 184),
                        new RectangleF(0, Height / 2f - 30, Width, 28), StringAlignment.Center);
                    Cizim.Yazi(g, "Başlatmak için aşağıdaki düğmeye basın", Tema.YaziNormal, Color.FromArgb(100, 116, 139),
                        new RectangleF(0, Height / 2f, Width, 22), StringAlignment.Center);
                }
                else
                {
                    var hedef = Sigdir(_goruntu.Size, Size);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.DrawImage(_goruntu, hedef);
                    float olcek = hedef.Width / _goruntu.Width;
                    foreach (var y in _yuzler) YuzCiz(g, y, hedef, olcek);
                }

                if (_canli) RozetCiz(g, "Canlı", Color.FromArgb(239, 68, 68), 12, 12, solaDayali: true);
                if (!string.IsNullOrEmpty(_sagUst)) RozetCiz(g, _sagUst, null, Width - 12, 12, solaDayali: false);
                if (_bildirimBaslik != null) BildirimCiz(g);

                g.ResetClip();
            }
        }

        private static RectangleF Sigdir(Size kaynak, Size alan)
        {
            float olcek = Math.Min((float)alan.Width / kaynak.Width, (float)alan.Height / kaynak.Height);
            float w = kaynak.Width * olcek, h = kaynak.Height * olcek;
            return new RectangleF((alan.Width - w) / 2, (alan.Height - h) / 2, w, h);
        }

        private void YuzCiz(Graphics g, YuzCizimi y, RectangleF hedef, float olcek)
        {
            var r = new RectangleF(hedef.X + y.Kutu.X * olcek, hedef.Y + y.Kutu.Y * olcek,
                y.Kutu.Width * olcek, y.Kutu.Height * olcek);
            Color renk = y.Tanindi == true ? Tema.BasariRenk
                       : y.Tanindi == false ? Tema.TehlikeAcik
                       : Color.White;

            float boy = Math.Min(r.Width, r.Height) * 0.22f;
            using (var k = new Pen(renk, 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                // dört köşede L biçimli çizgiler
                g.DrawLines(k, new[] { new PointF(r.X, r.Y + boy), new PointF(r.X, r.Y), new PointF(r.X + boy, r.Y) });
                g.DrawLines(k, new[] { new PointF(r.Right - boy, r.Y), new PointF(r.Right, r.Y), new PointF(r.Right, r.Y + boy) });
                g.DrawLines(k, new[] { new PointF(r.X, r.Bottom - boy), new PointF(r.X, r.Bottom), new PointF(r.X + boy, r.Bottom) });
                g.DrawLines(k, new[] { new PointF(r.Right - boy, r.Bottom), new PointF(r.Right, r.Bottom), new PointF(r.Right, r.Bottom - boy) });
            }

            if (string.IsNullOrEmpty(y.Etiket)) return;
            var olcu = g.MeasureString(y.Etiket, Tema.YaziKalin);
            float w = olcu.Width + 20, h = 26;
            var etiket = new RectangleF(r.X + r.Width / 2 - w / 2, r.Bottom + 8, w, h);
            using (var yol = Cizim.Yuvarlak(etiket, h / 2))
            using (var b = new SolidBrush(renk))
                g.FillPath(b, yol);
            Color yaziRengi = y.Tanindi == true ? Color.FromArgb(5, 46, 22)
                            : y.Tanindi == false ? Color.White
                            : Tema.Metin;
            Cizim.Yazi(g, y.Etiket, Tema.YaziKalin, yaziRengi, etiket, StringAlignment.Center);
        }

        private void RozetCiz(Graphics g, string metin, Color? nokta, float x, float y, bool solaDayali)
        {
            var olcu = g.MeasureString(metin, Tema.YaziKucukKalin);
            float w = olcu.Width + (nokta.HasValue ? 30 : 18), h = 24;
            var r = new RectangleF(solaDayali ? x : x - w, y, w, h);
            using (var yol = Cizim.Yuvarlak(r, h / 2))
            using (var b = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                g.FillPath(b, yol);
            float tx = r.X + 9;
            if (nokta.HasValue)
            {
                using (var b = new SolidBrush(nokta.Value))
                    g.FillEllipse(b, tx, r.Y + h / 2 - 4, 8, 8);
                tx += 13;
            }
            Cizim.Yazi(g, metin, Tema.YaziKucukKalin, Tema.Metin, new RectangleF(tx, r.Y, r.Right - tx, h));
        }

        private void BildirimCiz(Graphics g)
        {
            var r = new RectangleF(14, Height - 14 - 60, Width - 28, 60);
            using (var yol = Cizim.Yuvarlak(r, 12))
            using (var b = new SolidBrush(Color.White))
                g.FillPath(b, yol);

            Color simgeZemin = _bildirimBasarili ? Color.FromArgb(220, 252, 231) : Color.FromArgb(254, 226, 226);
            Color simgeRenk = _bildirimBasarili ? Color.FromArgb(22, 163, 74) : Color.FromArgb(220, 38, 38);
            Color baslikRenk = _bildirimBasarili ? Color.FromArgb(20, 83, 45) : Color.FromArgb(127, 29, 29);
            Color altRenk = _bildirimBasarili ? Color.FromArgb(21, 128, 61) : Color.FromArgb(185, 28, 28);

            var simge = new RectangleF(r.X + 14, r.Y + 14, 32, 32);
            using (var b = new SolidBrush(simgeZemin))
                g.FillEllipse(b, simge);
            using (var k = new Pen(simgeRenk, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (_bildirimBasarili)
                    g.DrawLines(k, new[]
                    {
                        new PointF(simge.X + 9, simge.Y + 16.5f), new PointF(simge.X + 14, simge.Y + 21.5f),
                        new PointF(simge.X + 23, simge.Y + 11)
                    });
                else
                {
                    g.DrawLine(k, simge.X + 11, simge.Y + 11, simge.X + 21, simge.Y + 21);
                    g.DrawLine(k, simge.X + 21, simge.Y + 11, simge.X + 11, simge.Y + 21);
                }
            }

            float tx = simge.Right + 12;
            Cizim.Yazi(g, _bildirimBaslik, Tema.YaziBaslik, baslikRenk, new RectangleF(tx, r.Y + 9, r.Right - tx - 10, 24));
            Cizim.Yazi(g, _bildirimAlt, Tema.YaziNormal, altRenk, new RectangleF(tx, r.Y + 32, r.Right - tx - 10, 20));
        }
    }

    /// <summary>"Son gelenler" listesindeki satır.</summary>
    public class SonGelen
    {
        public SonGelen(string ad, string no, DateTime zaman)
        {
            Ad = ad;
            No = no;
            Zaman = zaman;
        }

        public string Ad { get; }
        public string No { get; }
        public DateTime Zaman { get; }
    }

    /// <summary>
    /// Baş harfli yuvarlak avatar. Renk öğrenci numarasından seçilir; öğretmen programı ve web panel
    /// (Yoklama.Panel/src/components/Avatar.tsx) aynı paleti ve aynı hesabı kullanır.
    /// </summary>
    public static class AvatarCizici
    {
        private static readonly Color[][] Paletler =
        {
            new[] { Color.FromArgb(219, 234, 254), Color.FromArgb(30, 64, 175) },
            new[] { Color.FromArgb(243, 232, 255), Color.FromArgb(107, 33, 168) },
            new[] { Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14) },
            new[] { Color.FromArgb(220, 252, 231), Color.FromArgb(22, 101, 52) },
            new[] { Color.FromArgb(252, 231, 243), Color.FromArgb(157, 23, 77) },
            new[] { Color.FromArgb(204, 251, 241), Color.FromArgb(17, 94, 89) },
        };

        public static void Ciz(Graphics g, RectangleF alan, string ad, string no)
        {
            int toplam = 0;
            foreach (char ch in no ?? "") toplam += ch; // aynı öğrenci her açılışta aynı renk
            var palet = Paletler[toplam % Paletler.Length];
            using (var b = new SolidBrush(palet[0]))
                g.FillEllipse(b, alan);
            Cizim.Yazi(g, BasHarfler(ad), Tema.YaziKucukKalin, palet[1], alan, StringAlignment.Center);
        }

        public static string BasHarfler(string ad)
        {
            if (string.IsNullOrWhiteSpace(ad)) return "?";
            var parcalar = ad.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string ilk = parcalar[0].Substring(0, 1);
            string son = parcalar.Length > 1 ? parcalar[parcalar.Length - 1].Substring(0, 1) : "";
            return (ilk + son).ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        }
    }

    /// <summary>Baş harfli yuvarlak avatar, ad, numara ve saat gösteren liste.</summary>
    public class SonGelenListesi : ListBox
    {
        public SonGelenListesi()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 46;
            BorderStyle = BorderStyle.None;
            BackColor = Tema.Kart;
            IntegralHeight = false;
            SelectionMode = SelectionMode.None;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var g = e.Graphics;
            Cizim.Hazirla(g);
            var r = e.Bounds;
            using (var b = new SolidBrush(Tema.Kart))
                g.FillRectangle(b, r);
            if (e.Index > 0)
                using (var k = new Pen(Tema.Ayirac))
                    g.DrawLine(k, r.X + 6, r.Y, r.Right - 6, r.Y);

            if (!(Items[e.Index] is SonGelen s)) return;

            var avatar = new RectangleF(r.X + 6, r.Y + 7, 32, 32);
            AvatarCizici.Ciz(g, avatar, s.Ad, s.No);

            float tx = avatar.Right + 10;
            Cizim.Yazi(g, s.Ad, Tema.YaziKalin, Tema.Metin, new RectangleF(tx, r.Y + 5, r.Width - tx - 60, 20));
            Cizim.Yazi(g, s.No, Tema.YaziKucuk, Tema.SolukMetin, new RectangleF(tx, r.Y + 23, r.Width - tx - 60, 18));
            Cizim.Yazi(g, s.Zaman.ToString("HH:mm"), Tema.YaziKucuk, Tema.SolukMetin,
                new RectangleF(r.Right - 60, r.Y, 52, r.Height), StringAlignment.Far);
        }
    }

    /// <summary>Başlıktaki mavi kare logo ("YS"), öğretmen panelindekiyle aynı.</summary>
    public class Logo : Control
    {
        public Logo()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(38, 38);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Cizim.Hazirla(g);
            g.Clear(BackColor);
            using (var yol = Cizim.Yuvarlak(new RectangleF(0, 0, Width - 1, Height - 1), 10))
            using (var b = new SolidBrush(Tema.BirincilRenk))
                g.FillPath(b, yol);
            Cizim.Yazi(g, "YS", Tema.YaziBaslik, Color.White, new RectangleF(0, 0, Width, Height), StringAlignment.Center);
        }
    }
}
