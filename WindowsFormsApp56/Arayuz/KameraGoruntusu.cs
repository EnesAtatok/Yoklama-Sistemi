using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Threading;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Yoklama.Arayuz;

namespace WindowsFormsApp56
{
    /// <summary>Kare üzerinde çizilecek yüz: kutu, etiket ve tanınma durumu.</summary>
    public class YuzCizimi
    {
        public YuzCizimi(System.Drawing.Rectangle kutu, string etiket, bool? tanindi)
        {
            Kutu = kutu;
            Etiket = etiket;
            Tanindi = tanindi;
        }

        /// <summary>Yüzün karedeki yeri (piksel).</summary>
        public System.Drawing.Rectangle Kutu { get; }

        /// <summary>Yüzün altındaki etiket; null ise etiket çizilmez (tanıma kapalı).</summary>
        public string Etiket { get; }

        /// <summary>true: tanındı (yeşil), false: tanınmadı (kırmızı), null: tanıma kapalı (beyaz).</summary>
        public bool? Tanindi { get; }
    }

    /// <summary>
    /// Kamera görüntüsü ve üstündeki çizimler: köşeli yüz çerçevesi, isim etiketi, "Canlı" rozeti,
    /// sağ üst bilgi ve yoklama bildirimi. Kare OpenCV'den doğrudan ekran bitmap'ine yazılır (ara kopya yok).
    /// </summary>
    public class KameraGoruntusu : Control
    {
        private static readonly IBrush Zemin = new ImmutableSolidColorBrush(Tema.KameraZeminRenk);
        private static readonly IBrush BosBaslikRengi = new ImmutableSolidColorBrush(Color.FromRgb(148, 163, 184));
        private static readonly IBrush BosAltRengi = new ImmutableSolidColorBrush(Color.FromRgb(100, 116, 139));
        private static readonly IBrush YariSaydamBeyaz = new ImmutableSolidColorBrush(Color.FromArgb(235, 255, 255, 255));
        private static readonly IBrush TaninanYazi = new ImmutableSolidColorBrush(Color.FromRgb(5, 46, 22));
        private static readonly Typeface Normal = new Typeface(FontFamily.Default);
        private static readonly Typeface Kalin = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);

        private WriteableBitmap _goruntu;
        private readonly List<YuzCizimi> _yuzler = new List<YuzCizimi>();
        private readonly DispatcherTimer _bildirimSayaci = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private string _bildirimBaslik, _bildirimAlt;
        private bool _bildirimBasarili;
        private bool _canli;
        private string _sagUst;

        public KameraGoruntusu()
        {
            ClipToBounds = true;
            _bildirimSayaci.Tick += (s, e) =>
            {
                _bildirimSayaci.Stop();
                _bildirimBaslik = null;
                InvalidateVisual();
            };
        }

        /// <summary>Görüntü yokken ortada yazan başlık ve alt yazı.</summary>
        public string BosBaslik { get; set; } = "Kamera kapalı";
        public string BosAlt { get; set; } = "Başlatmak için aşağıdaki düğmeye basın";

        public bool Canli
        {
            get => _canli;
            set { _canli = value; InvalidateVisual(); }
        }

        /// <summary>Sağ üstteki küçük bilgi (ör. "Eşik 80").</summary>
        public string SagUstBilgi
        {
            get => _sagUst;
            set { _sagUst = value; InvalidateVisual(); }
        }

        /// <summary>Yeni kareyi (BGR) gösterir. Kare kopyalanır; çağıran sonra serbest bırakabilir.</summary>
        public void GoruntuAyarla(Mat kare, IEnumerable<YuzCizimi> yuzler)
        {
            if (kare == null || kare.IsEmpty) return;
            var boyut = new PixelSize(kare.Width, kare.Height);
            if (_goruntu == null || _goruntu.PixelSize != boyut)
            {
                _goruntu?.Dispose();
                _goruntu = new WriteableBitmap(boyut, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
            }
            using (var cerceve = _goruntu.Lock())
            using (var hedef = new Mat(boyut.Height, boyut.Width, DepthType.Cv8U, 4, cerceve.Address, cerceve.RowBytes))
            {
                // BGR (ya da gri) kareyi ekranın BGRA biçimine, doğrudan bitmap belleğine çevir.
                // Boyut ve tür aynı olduğu için OpenCV hedefi yeniden ayırmaz, bitmap'in üstüne yazar.
                if (kare.NumberOfChannels == 4) kare.CopyTo(hedef);
                else CvInvoke.CvtColor(kare, hedef, kare.NumberOfChannels == 1 ? ColorConversion.Gray2Bgra : ColorConversion.Bgr2Bgra);
            }
            _yuzler.Clear();
            if (yuzler != null) _yuzler.AddRange(yuzler);
            InvalidateVisual();
        }

        public void Temizle()
        {
            _goruntu?.Dispose();
            _goruntu = null;
            _yuzler.Clear();
            InvalidateVisual();
        }

        /// <summary>Görüntünün altında 3 saniye kalan bildirim (yeşil: başarılı, kırmızı: ret).</summary>
        public void BildirimGoster(string baslik, string alt, bool basarili)
        {
            _bildirimBaslik = baslik;
            _bildirimAlt = alt;
            _bildirimBasarili = basarili;
            _bildirimSayaci.Stop();
            _bildirimSayaci.Start();
            InvalidateVisual();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            _bildirimSayaci.Stop();
        }

        public override void Render(DrawingContext ctx)
        {
            var alan = new Rect(Bounds.Size);
            using (ctx.PushClip(new RoundedRect(alan, 14)))
            {
                ctx.FillRectangle(Zemin, alan);

                if (_goruntu == null)
                {
                    YaziOrtala(ctx, BosBaslik, Kalin, Tema.YaziBaslik, BosBaslikRengi, alan.Height / 2 - 30);
                    YaziOrtala(ctx, BosAlt, Normal, Tema.YaziNormal, BosAltRengi, alan.Height / 2);
                }
                else
                {
                    var hedef = Sigdir(_goruntu.Size, alan.Size);
                    ctx.DrawImage(_goruntu, new Rect(_goruntu.Size), hedef);
                    double olcek = hedef.Width / _goruntu.PixelSize.Width;
                    foreach (var y in _yuzler) YuzCiz(ctx, y, hedef, olcek);
                }

                if (_canli) RozetCiz(ctx, "Canlı", Tema.TehlikeAcik, 12, 12, solaDayali: true);
                if (!string.IsNullOrEmpty(_sagUst)) RozetCiz(ctx, _sagUst, null, alan.Width - 12, 12, solaDayali: false);
                if (_bildirimBaslik != null) BildirimCiz(ctx, alan);
            }
        }

        private static Rect Sigdir(Size kaynak, Size alan)
        {
            double olcek = Math.Min(alan.Width / kaynak.Width, alan.Height / kaynak.Height);
            double w = kaynak.Width * olcek, h = kaynak.Height * olcek;
            return new Rect((alan.Width - w) / 2, (alan.Height - h) / 2, w, h);
        }

        private static void YuzCiz(DrawingContext ctx, YuzCizimi y, Rect hedef, double olcek)
        {
            var r = new Rect(hedef.X + y.Kutu.X * olcek, hedef.Y + y.Kutu.Y * olcek, y.Kutu.Width * olcek, y.Kutu.Height * olcek);
            IBrush renk = y.Tanindi == true ? Tema.Basari : y.Tanindi == false ? Tema.TehlikeAcik : Brushes.White;

            // dört köşede L biçimli çizgiler
            double boy = Math.Min(r.Width, r.Height) * 0.22;
            var k = new Pen(renk, 3.5, lineCap: PenLineCap.Round);
            Kose(ctx, k, r.TopLeft, boy, boy);
            Kose(ctx, k, r.TopRight, -boy, boy);
            Kose(ctx, k, r.BottomLeft, boy, -boy);
            Kose(ctx, k, r.BottomRight, -boy, -boy);

            if (string.IsNullOrEmpty(y.Etiket)) return;
            var yazi = Metin(y.Etiket, Kalin, Tema.YaziNormal,
                y.Tanindi == true ? TaninanYazi : y.Tanindi == false ? Brushes.White : Tema.Metin);
            double w = yazi.Width + 20, h = 26;
            var etiket = new Rect(r.X + r.Width / 2 - w / 2, r.Bottom + 8, w, h);
            ctx.DrawRectangle(renk, null, etiket, h / 2, h / 2);
            ctx.DrawText(yazi, new Point(etiket.X + 10, etiket.Y + (h - yazi.Height) / 2));
        }

        private static void Kose(DrawingContext ctx, IPen k, Point p, double dx, double dy)
        {
            ctx.DrawLine(k, new Point(p.X, p.Y + dy), p);
            ctx.DrawLine(k, p, new Point(p.X + dx, p.Y));
        }

        private static void RozetCiz(DrawingContext ctx, string metin, IBrush nokta, double x, double y, bool solaDayali)
        {
            var yazi = Metin(metin, Kalin, Tema.YaziKucuk, Tema.Metin);
            double w = yazi.Width + (nokta != null ? 31 : 18), h = 24;
            var r = new Rect(solaDayali ? x : x - w, y, w, h);
            ctx.DrawRectangle(YariSaydamBeyaz, null, r, h / 2, h / 2);
            double tx = r.X + 9;
            if (nokta != null)
            {
                ctx.DrawEllipse(nokta, null, new Point(tx + 4, r.Y + h / 2), 4, 4);
                tx += 13;
            }
            ctx.DrawText(yazi, new Point(tx, r.Y + (h - yazi.Height) / 2));
        }

        private void BildirimCiz(DrawingContext ctx, Rect alan)
        {
            var r = new Rect(14, alan.Height - 14 - 60, alan.Width - 28, 60);
            ctx.DrawRectangle(Brushes.White, null, r, 12, 12);

            IBrush simgeZemin = R(_bildirimBasarili ? Color.FromRgb(220, 252, 231) : Color.FromRgb(254, 226, 226));
            IBrush simgeRenk = _bildirimBasarili ? Tema.BasariKoyu : Tema.Tehlike;
            IBrush baslikRenk = R(_bildirimBasarili ? Color.FromRgb(20, 83, 45) : Color.FromRgb(127, 29, 29));
            IBrush altRenk = R(_bildirimBasarili ? Color.FromRgb(21, 128, 61) : Color.FromRgb(185, 28, 28));

            var merkez = new Point(r.X + 30, r.Y + 30);
            ctx.DrawEllipse(simgeZemin, null, merkez, 16, 16);
            var k = new Pen(simgeRenk, 2.5, lineCap: PenLineCap.Round);
            double sx = merkez.X - 16, sy = merkez.Y - 16;
            if (_bildirimBasarili)
            {
                ctx.DrawLine(k, new Point(sx + 9, sy + 16.5), new Point(sx + 14, sy + 21.5));
                ctx.DrawLine(k, new Point(sx + 14, sy + 21.5), new Point(sx + 23, sy + 11));
            }
            else
            {
                ctx.DrawLine(k, new Point(sx + 11, sy + 11), new Point(sx + 21, sy + 21));
                ctx.DrawLine(k, new Point(sx + 21, sy + 11), new Point(sx + 11, sy + 21));
            }

            double tx = merkez.X + 28, genislik = r.Right - tx - 10;
            var baslik = Metin(_bildirimBaslik, Kalin, Tema.YaziBaslik, baslikRenk, genislik);
            var alt = Metin(_bildirimAlt ?? "", Normal, Tema.YaziNormal, altRenk, genislik);
            ctx.DrawText(baslik, new Point(tx, r.Y + 9));
            ctx.DrawText(alt, new Point(tx, r.Y + 33));
        }

        private void YaziOrtala(DrawingContext ctx, string metin, Typeface yuz, double boyut, IBrush renk, double y)
        {
            var yazi = Metin(metin, yuz, boyut, renk, Bounds.Width - 20);
            ctx.DrawText(yazi, new Point((Bounds.Width - yazi.Width) / 2, y));
        }

        private static FormattedText Metin(string metin, Typeface yuz, double boyut, IBrush renk, double enFazlaGenislik = 0)
        {
            var f = new FormattedText(metin ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, yuz, boyut, renk);
            if (enFazlaGenislik > 0)
            {
                f.MaxTextWidth = enFazlaGenislik;
                f.MaxLineCount = 1;
                f.Trimming = TextTrimming.CharacterEllipsis;
            }
            return f;
        }

        private static IBrush R(Color c) => new ImmutableSolidColorBrush(c);
    }
}
