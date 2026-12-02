using System;
using System.Drawing;
using System.Windows.Forms;
using WindowsFormsApp56;
using Yoklama.Ortak;

namespace Yoklama.Ogretmen
{
    /// <summary>
    /// Oturumdaki öğrenciler: avatar, ad, numara, durum, saat, kaynak ve sağda elle düzeltme düğmesi.
    /// Düğmeye basılınca <see cref="DuzeltIstendi"/> olayı (öğrenci, yeni durum) çalışır.
    /// </summary>
    public class OgrenciSatirListesi : ListBox
    {
        private int _uzerindeki = -1;
        private int? _islemdekiId;
        private int? _vurguluId;
        private bool _saltOkunur;

        // Sütunların satır içindeki x konumları (OturumForm başlık satırını da bunlara göre hizalar)
        public const int KolonAd = 58;
        public const int KolonDurum = 300;
        public const int KolonSaat = 388;
        public const int KolonKaynak = 472;
        public const int DugmeGenislik = 132;
        public const int DugmeSagBosluk = 12;

        public event Action<OgrenciSatiri, bool> DuzeltIstendi;

        public OgrenciSatirListesi()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 56;
            BorderStyle = BorderStyle.None;
            BackColor = Tema.Kart;
            IntegralHeight = false;
            SelectionMode = SelectionMode.None;
        }

        /// <summary>Elle düzeltmesi sürmekte olan öğrenci (düğmesi "İşleniyor..." olur).</summary>
        public int? IslemdekiId
        {
            get => _islemdekiId;
            set { var eski = _islemdekiId; _islemdekiId = value; SatiriYenidenCiz(eski); SatiriYenidenCiz(value); }
        }

        /// <summary>Yeni gelen öğrenci; satırı açık yeşil görünür.</summary>
        public int? VurguluId
        {
            get => _vurguluId;
            set { var eski = _vurguluId; _vurguluId = value; SatiriYenidenCiz(eski); SatiriYenidenCiz(value); }
        }

        private void SatiriYenidenCiz(int? ogrenciId)
        {
            if (ogrenciId == null) return;
            for (int i = 0; i < Items.Count; i++)
                if (Items[i] is OgrenciSatiri o && o.OgrenciId == ogrenciId)
                    Invalidate(GetItemRectangle(i));
        }

        /// <summary>Oturum kapandıysa düzeltme düğmeleri gizlenir.</summary>
        public bool SaltOkunur
        {
            get => _saltOkunur;
            set { if (_saltOkunur == value) return; _saltOkunur = value; Invalidate(); }
        }

        private Rectangle DugmeAlani(Rectangle satir) =>
            new Rectangle(satir.Right - DugmeSagBosluk - DugmeGenislik, satir.Y + 12, DugmeGenislik, 32);

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var g = e.Graphics;
            Cizim.Hazirla(g);
            var r = e.Bounds;
            if (!(Items[e.Index] is OgrenciSatiri o)) return;

            Color zemin = o.OgrenciId == _vurguluId ? Color.FromArgb(240, 253, 244) : Tema.Kart;
            using (var b = new SolidBrush(zemin))
                g.FillRectangle(b, r);
            if (e.Index > 0)
                using (var k = new Pen(Tema.Ayirac))
                    g.DrawLine(k, r.X + 8, r.Y, r.Right - 8, r.Y);

            AvatarCizici.Ciz(g, new RectangleF(r.X + 12, r.Y + 11, 34, 34), o.AdSoyad, o.OgrenciNo);

            // Ad ve numara; rızası yoksa numaranın yanında küçük uyarı
            float x = r.X + KolonAd;
            float adGenislik = KolonDurum - KolonAd - 16;
            Cizim.Yazi(g, o.AdSoyad, Tema.YaziKalin, Tema.Metin, new RectangleF(x, r.Y + 8, adGenislik, 22));
            Cizim.Yazi(g, o.OgrenciNo, Tema.YaziKucuk, Tema.SolukMetin, new RectangleF(x, r.Y + 29, 90, 18));
            if (o.RizaTarihi == null)
                Hap(g, "Rıza yok", x + 92, r.Y + 29, Tema.RozetSari, kucuk: true);

            Hap(g, o.Geldi ? "Geldi" : "Gelmedi", r.X + KolonDurum, r.Y + 17, o.Geldi ? Tema.RozetYesil : Tema.RozetKirmizi);

            if (o.Geldi && o.Zaman.HasValue)
            {
                Cizim.Yazi(g, Zaman.Yerel(o.Zaman.Value).ToString("HH:mm:ss"), Tema.YaziNormal, Tema.Metin,
                    new RectangleF(r.X + KolonSaat, r.Y, 80, r.Height));
                if (o.Kaynak == YoklamaKaynagi.Elle)
                    Hap(g, "Elle", r.X + KolonKaynak, r.Y + 17, Tema.RozetMavi);
                else
                    Hap(g, "Kamera" + (o.Mesafe.HasValue ? " · " + o.Mesafe.Value.ToString("0.#") : ""),
                        r.X + KolonKaynak, r.Y + 17, new[] { Color.FromArgb(237, 233, 254), Color.FromArgb(109, 40, 217) });
            }
            else
            {
                Cizim.Yazi(g, "—", Tema.YaziNormal, Tema.PasifMetin, new RectangleF(r.X + KolonSaat, r.Y, 80, r.Height));
                Cizim.Yazi(g, "—", Tema.YaziNormal, Tema.PasifMetin, new RectangleF(r.X + KolonKaynak, r.Y, 80, r.Height));
            }

            if (_saltOkunur) return;
            var d = DugmeAlani(r);
            bool islemde = o.OgrenciId == _islemdekiId;
            bool uzerinde = e.Index == _uzerindeki && !islemde;
            string metin = islemde ? "İşleniyor..." : o.Geldi ? "Geri Al (Gelmedi)" : "Geldi İşaretle";
            Color dZemin, dYazi, dKenar;
            if (o.Geldi)
            {
                dZemin = uzerinde ? Tema.IkincilUzerinde : Color.White;
                dYazi = Tema.Metin;
                dKenar = Tema.Kenar;
            }
            else
            {
                dZemin = uzerinde ? Color.FromArgb(219, 234, 254) : Color.FromArgb(239, 246, 255);
                dYazi = Tema.BirincilRenk;
                dKenar = Color.FromArgb(191, 219, 254);
            }
            if (islemde) { dZemin = Tema.PasifArka; dYazi = Tema.PasifMetin; dKenar = Tema.PasifArka; }
            using (var yol = Cizim.Yuvarlak(d, 8))
            using (var b = new SolidBrush(dZemin))
            using (var k = new Pen(dKenar))
            {
                g.FillPath(b, yol);
                g.DrawPath(k, yol);
            }
            Cizim.Yazi(g, metin, Tema.YaziKucukKalin, dYazi, d, StringAlignment.Center);
        }

        private static readonly Font YaziMini = new Font("Segoe UI Semibold", 7.5F);

        private static void Hap(Graphics g, string metin, float x, float y, Color[] renk, bool kucuk = false)
        {
            var yazi = kucuk ? YaziMini : Tema.YaziKucukKalin;
            var olcu = g.MeasureString(metin, yazi);
            float h = kucuk ? 17 : 22;
            var r = new RectangleF(x, y, olcu.Width + (kucuk ? 10 : 16), h);
            using (var yol = Cizim.Yuvarlak(r, h / 2))
            using (var b = new SolidBrush(renk[0]))
                g.FillPath(b, yol);
            Cizim.Yazi(g, metin, yazi, renk[1], r, StringAlignment.Center);
        }

        /// <summary>Yalnızca verilen satırın düğmesini yeniden çizer (bütün liste titremesin).</summary>
        private void DugmeyiYenidenCiz(int index)
        {
            if (index < 0 || index >= Items.Count) return;
            Invalidate(DugmeAlani(GetItemRectangle(index)));
        }

        /// <summary>
        /// Listeyi verilen öğrencilerle günceller. Aynı öğrenciler aynı sırada ise satırlar yerinde değiştirilir,
        /// liste silinip doldurulmaz; böylece 3 saniyelik yenileme titreme ve kaydırma kayması yapmaz.
        /// </summary>
        public void Guncelle(System.Collections.Generic.IList<OgrenciSatiri> yeni)
        {
            bool ayniSira = yeni.Count == Items.Count;
            for (int i = 0; ayniSira && i < yeni.Count; i++)
                ayniSira = Items[i] is OgrenciSatiri o && o.OgrenciId == yeni[i].OgrenciId;

            if (ayniSira)
            {
                for (int i = 0; i < yeni.Count; i++)
                {
                    var eski = (OgrenciSatiri)Items[i];
                    if (AyniGorunur(eski, yeni[i])) continue;
                    Items[i] = yeni[i]; // yalnızca değişen satır yeniden çizilir
                }
                return;
            }

            int ust = TopIndex;
            BeginUpdate();
            Items.Clear();
            foreach (var o in yeni) Items.Add(o);
            if (ust < Items.Count) TopIndex = ust;
            EndUpdate();
            _uzerindeki = -1;
        }

        private static bool AyniGorunur(OgrenciSatiri a, OgrenciSatiri b) =>
            a.Geldi == b.Geldi && a.Zaman == b.Zaman && a.Kaynak == b.Kaynak && a.Mesafe == b.Mesafe &&
            a.AdSoyad == b.AdSoyad && (a.RizaTarihi == null) == (b.RizaTarihi == null);

        private bool DugmeUstunde(Point p, out int index)
        {
            index = IndexFromPoint(p);
            if (_saltOkunur || index < 0 || index >= Items.Count) return false;
            return DugmeAlani(GetItemRectangle(index)).Contains(p);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int yeni = DugmeUstunde(e.Location, out int i) ? i : -1;
            if (yeni == _uzerindeki) return; // değişiklik yoksa hiçbir şey çizme
            Cursor = yeni >= 0 ? Cursors.Hand : Cursors.Default;
            int eski = _uzerindeki;
            _uzerindeki = yeni;
            DugmeyiYenidenCiz(eski);
            DugmeyiYenidenCiz(yeni);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_uzerindeki < 0) return;
            int eski = _uzerindeki;
            _uzerindeki = -1;
            Cursor = Cursors.Default;
            DugmeyiYenidenCiz(eski);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || !DugmeUstunde(e.Location, out int i)) return;
            if (Items[i] is OgrenciSatiri o && o.OgrenciId != _islemdekiId && _islemdekiId == null)
                DuzeltIstendi?.Invoke(o, !o.Geldi);
        }
    }

    /// <summary>Sağ altta 4 saniye görünen "… geldi" bildirimi.</summary>
    public class GelisBildirimi : Control
    {
        private readonly Timer _sayac = new Timer { Interval = 4000 };
        private string _ad, _no, _alt;

        public GelisBildirimi()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(350, 70);
            Visible = false;
            _sayac.Tick += (s, e) => { _sayac.Stop(); Visible = false; };
        }

        public void Goster(string ad, string no, string alt)
        {
            _ad = ad;
            _no = no;
            _alt = alt;
            _sayac.Stop();
            _sayac.Start();
            Visible = true;
            BringToFront();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _sayac.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Cizim.Hazirla(g);
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var yol = Cizim.Yuvarlak(r, 12))
            {
                using (var b = new SolidBrush(Color.White))
                    g.FillPath(b, yol);
                g.SetClip(yol);
                using (var b = new SolidBrush(Tema.BasariRenk))
                    g.FillRectangle(b, 0, 0, 5, Height);
                g.ResetClip();
                using (var k = new Pen(Color.FromArgb(187, 247, 208)))
                    g.DrawPath(k, yol);
            }
            AvatarCizici.Ciz(g, new RectangleF(18, 15, 40, 40), _ad, _no);
            Cizim.Yazi(g, _ad + " geldi", Tema.YaziBaslik, Color.FromArgb(20, 83, 45), new RectangleF(70, 12, Width - 80, 24));
            Cizim.Yazi(g, _alt, Tema.YaziKucuk, Color.FromArgb(21, 128, 61), new RectangleF(70, 37, Width - 80, 20));
        }
    }
}
