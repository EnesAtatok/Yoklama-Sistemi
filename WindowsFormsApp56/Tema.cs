using System.Drawing;
using System.Windows.Forms;

namespace WindowsFormsApp56
{
    /// <summary>Butonun görevi; rengi buna göre seçilir.</summary>
    public enum ButonTuru
    {
        /// <summary>Beyaz, ince kenarlı (varsayılan).</summary>
        Ikincil,
        /// <summary>Mavi: ekrandaki ana işlem (Kamerayı Başlat, Kaydı Başlat...).</summary>
        Birincil,
        /// <summary>Kırmızı: geri alınamayan işlem (Sil).</summary>
        Tehlike
    }

    /// <summary>
    /// Kamera uygulamasının ortak görünümü: renkler, yazı tipleri, düz butonlar ve üst başlık çubuğu.
    /// Kart, rozet, anahtar gibi çizilen bileşenler Arayuz/Bilesenler.cs'te.
    /// Bir forma uygulamak için ArayuzuKur'un sonunda Tema.Uygula(this) çağrılır; ana işlem butonları
    /// ayrıca Tema.Birincil / Tema.Tehlike ile işaretlenir. Renk değişecekse yalnızca bu dosya değişir.
    /// </summary>
    public static class Tema
    {
        // Açık tema; öğretmen paneliyle aynı renk ailesi (Tailwind slate / blue / green)
        public static readonly Color ArkaPlan = Color.FromArgb(248, 250, 252);
        public static readonly Color Kart = Color.White;
        public static readonly Color KartKenar = Color.FromArgb(226, 232, 240);
        public static readonly Color Ayirac = Color.FromArgb(241, 245, 249);
        public static readonly Color Metin = Color.FromArgb(15, 23, 42);
        public static readonly Color SolukMetin = Color.FromArgb(100, 116, 139);
        public static readonly Color Kenar = Color.FromArgb(203, 213, 225);
        public static readonly Color BaslikArka = Color.FromArgb(15, 23, 42);
        public static readonly Color KameraZemin = Color.FromArgb(15, 23, 42);
        public static readonly Color BirincilRenk = Color.FromArgb(37, 99, 235);
        public static readonly Color BirincilKoyu = Color.FromArgb(29, 78, 216);
        public static readonly Color BasariRenk = Color.FromArgb(34, 197, 94);
        public static readonly Color TehlikeRenk = Color.FromArgb(220, 38, 38);
        public static readonly Color TehlikeKoyu = Color.FromArgb(185, 28, 28);
        public static readonly Color TehlikeAcik = Color.FromArgb(239, 68, 68);
        public static readonly Color IkincilUzerinde = Color.FromArgb(241, 245, 249);
        public static readonly Color PasifArka = Color.FromArgb(226, 232, 240);
        public static readonly Color PasifMetin = Color.FromArgb(148, 163, 184);

        // Rozet renkleri: (zemin, yazı, nokta)
        public static readonly Color[] RozetYesil = { Color.FromArgb(220, 252, 231), Color.FromArgb(22, 101, 52), Color.FromArgb(34, 197, 94) };
        public static readonly Color[] RozetMavi = { Color.FromArgb(219, 234, 254), Color.FromArgb(30, 64, 175), Color.FromArgb(59, 130, 246) };
        public static readonly Color[] RozetSari = { Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14), Color.FromArgb(245, 158, 11) };
        public static readonly Color[] RozetKirmizi = { Color.FromArgb(254, 226, 226), Color.FromArgb(153, 27, 27), Color.FromArgb(239, 68, 68) };
        public static readonly Color[] RozetGri = { Color.FromArgb(241, 245, 249), Color.FromArgb(51, 65, 85), Color.FromArgb(148, 163, 184) };

        public static readonly Font YaziNormal = new Font("Segoe UI", 9.5F);
        public static readonly Font YaziKalin = new Font("Segoe UI Semibold", 9.5F);
        public static readonly Font YaziKucuk = new Font("Segoe UI", 8.5F);
        public static readonly Font YaziKucukKalin = new Font("Segoe UI Semibold", 8.5F);
        public static readonly Font YaziBaslik = new Font("Segoe UI Semibold", 11.5F);
        public static readonly Font YaziSayac = new Font("Segoe UI Semibold", 26F);

        /// <summary>Rozeti verilen renk üçlüsüyle (zemin, yazı, nokta) günceller.</summary>
        public static void RozetAyarla(Rozet r, string metin, Color[] renk) => r.Ayarla(metin, renk[0], renk[1], renk[2]);

        /// <summary>Formun ve içindeki bütün kontrollerin görünümünü ayarlar.</summary>
        public static void Uygula(Form form)
        {
            form.BackColor = ArkaPlan;
            form.ForeColor = Metin;
            Gez(form);
        }

        public static void Birincil(Button b) => Stil(b, ButonTuru.Birincil);
        public static void Tehlike(Button b) => Stil(b, ButonTuru.Tehlike);
        public static void Ikincil(Button b) => Stil(b, ButonTuru.Ikincil);

        /// <summary>
        /// Formun üstüne yerleşen beyaz başlık çubuğu (Dock = Top, 52 px): solda logo, başlık ve alt başlık,
        /// altta ince çizgi. Sağ tarafa rozet ya da buton eklemek için dönen panele kontrol eklenir.
        /// </summary>
        public static Panel BaslikCubugu(string baslik, string altBaslik)
        {
            var panel = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Kart };
            panel.Paint += (s, e) =>
            {
                using (var k = new Pen(KartKenar))
                    e.Graphics.DrawLine(k, 0, panel.Height - 1, panel.Width, panel.Height - 1);
            };
            var logo = new Logo { Location = new Point(14, 9), Size = new Size(34, 34) };
            var lblBaslik = new Label
            {
                Text = baslik,
                AutoSize = true,
                Location = new Point(56, 7),
                ForeColor = Metin,
                Font = YaziBaslik
            };
            var lblAlt = new Label
            {
                Text = altBaslik,
                AutoSize = true,
                Location = new Point(57, 29),
                ForeColor = SolukMetin,
                Font = YaziKucuk
            };
            panel.Controls.Add(logo);
            panel.Controls.Add(lblBaslik);
            panel.Controls.Add(lblAlt);
            return panel;
        }

        private static void Gez(Control ust)
        {
            foreach (Control c in ust.Controls)
            {
                Bicimle(c);
                Gez(c);
            }
        }

        private static void Bicimle(Control c)
        {
            if (c is Button b)
            {
                // Birincil/Tehlike olarak işaretlenmiş butona dokunma
                if (!(b.Tag is ButonTuru)) Stil(b, ButonTuru.Ikincil);
            }
            else if (c is GroupBox g)
            {
                g.BackColor = Kart;
                g.ForeColor = Metin;
            }
            else if (c is SonGelenListesi)
            {
                // kendi çizimini yapar, kenarlığı yok
            }
            else if (c is ListView || c is ListBox)
            {
                c.BackColor = Kart;
                c.ForeColor = Metin;
                if (c is ListView lv) lv.BorderStyle = BorderStyle.FixedSingle;
                if (c is ListBox lb) lb.BorderStyle = BorderStyle.FixedSingle;
            }
        }

        private static void Stil(Button b, ButonTuru tur)
        {
            bool ilkKez = !(b.Tag is ButonTuru);
            b.Tag = tur;
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            if (ilkKez) b.EnabledChanged += (s, e) => Boya((Button)s);
            Boya(b);
        }

        /// <summary>Butonu türüne ve etkin olup olmadığına göre boyar.</summary>
        private static void Boya(Button b)
        {
            var tur = b.Tag is ButonTuru t ? t : ButonTuru.Ikincil;
            var fa = b.FlatAppearance;
            fa.BorderColor = Kenar;
            fa.BorderSize = tur == ButonTuru.Ikincil ? 1 : 0;

            if (!b.Enabled)
            {
                b.BackColor = PasifArka;
                b.ForeColor = PasifMetin;
                fa.MouseOverBackColor = PasifArka;
                fa.MouseDownBackColor = PasifArka;
                return;
            }

            switch (tur)
            {
                case ButonTuru.Birincil:
                    b.BackColor = BirincilRenk;
                    b.ForeColor = Color.White;
                    fa.MouseOverBackColor = BirincilKoyu;
                    fa.MouseDownBackColor = BirincilKoyu;
                    break;
                case ButonTuru.Tehlike:
                    b.BackColor = TehlikeRenk;
                    b.ForeColor = Color.White;
                    fa.MouseOverBackColor = TehlikeKoyu;
                    fa.MouseDownBackColor = TehlikeKoyu;
                    break;
                default:
                    b.BackColor = Kart;
                    b.ForeColor = Metin;
                    fa.MouseOverBackColor = IkincilUzerinde;
                    fa.MouseDownBackColor = PasifArka;
                    break;
            }
        }
    }
}
