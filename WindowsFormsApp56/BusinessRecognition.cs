using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;

namespace WindowsFormsApp56
{
    /// <summary>
    /// Yüz bulma (Haar cascade) ve tanıma işini birleştiren sınıf.
    /// Form sadece buradaki Process metodunu çağırır.
    /// </summary>
    public class BusinessRecognition : IDisposable
    {
        private readonly CascadeClassifier _cascade;
        public Classifier_Train Classifier { get; private set; }

        /// <summary>
        /// Etiketi (öğrenci no) ad soyada çevirir; bulamazsa null döndürmelidir.
        /// Atanmazsa ekranda etiketin kendisi görünür.
        /// </summary>
        public Func<string, string> AdCozucu { get; set; }

        /// <summary>
        /// Doğruluk testi modu (docs/test-verisi/dogruluk-test-plani.md): ad yerine öğrenci no gösterilir,
        /// "Bilinmiyor" durumunda da en yakın no ve uzaklık yazılır, ör. "Bilinmiyor (9000000004, 93)".
        /// </summary>
        public bool TestModu { get; set; }

        /// <summary>Son <see cref="Process"/> çağrısında eşiği geçen (tanınan) yüzler.</summary>
        public List<TanimaSonucu> SonTanimalar { get; } = new List<TanimaSonucu>();

        /// <summary>
        /// Son <see cref="Process"/> çağrısında bulunan bütün yüzler (kutu, etiket, tanındı mı).
        /// Ana ekran çerçeveyi ve ismi bunlarla kendisi çizer (Türkçe harfler doğru görünsün diye).
        /// </summary>
        public List<YuzCizimi> SonYuzler { get; } = new List<YuzCizimi>();

        /// <summary>
        /// true (varsayılan): çerçeve ve etiket OpenCV ile karenin üstüne çizilir.
        /// false: kareye dokunulmaz; çizim <see cref="SonYuzler"/> ile ekranda yapılır.
        /// </summary>
        public bool KareyeCiz { get; set; } = true;

        public BusinessRecognition(string cascadePath, string facesFolder)
        {
            if (!File.Exists(cascadePath))
                throw new FileNotFoundException("haarcascade_frontalface_default.xml bulunamadı.", cascadePath);

            // OpenCV, Windows'ta ASCII dışı karakter içeren yolları (ör. "Masaüstü") açamaz.
            // Bu yüzden XML'i .NET ile okuyup bellekten yüklüyoruz.
            _cascade = new CascadeClassifier();
            string xml = File.ReadAllText(cascadePath);
            using (var fs = new FileStorage(xml, FileStorage.Mode.Read | FileStorage.Mode.Memory))
            {
                if (!_cascade.Read(fs.GetFirstTopLevelNode()))
                    throw new InvalidOperationException("Haar cascade dosyası yüklenemedi: " + cascadePath);
            }

            Classifier = new Classifier_Train(facesFolder);
            Classifier.Train(); // klasörde kayıtlı yüz varsa açılışta eğit
        }

        public Rectangle[] DetectFaces(Mat frame)
        {
            using (var gray = new Mat())
            {
                CvInvoke.CvtColor(frame, gray, ColorConversion.Bgr2Gray);
                CvInvoke.EqualizeHist(gray, gray);
                return _cascade.DetectMultiScale(gray, 1.2, 5, new Size(80, 80));
            }
        }

        /// <summary>
        /// Karedeki yüzleri bulur; recognize true ise tanır. KareyeCiz true ise çerçeve ve isim karenin üstüne çizilir.
        /// En büyük yüzü lastFace olarak döndürür (kayıt için).
        /// </summary>
        public int Process(Mat frame, bool recognize, out Mat lastFace)
        {
            lastFace = null;
            SonTanimalar.Clear();
            SonYuzler.Clear();
            var faces = DetectFaces(frame);
            Rectangle biggest = Rectangle.Empty;
            using (var clean = frame.Clone()) // çerçeve çizilmemiş kopya
            {
            foreach (var rect in faces)
            {
                if (rect.Width * rect.Height > biggest.Width * biggest.Height) biggest = rect;

                string label = "Yuz";
                var color = new MCvScalar(0, 200, 0);
                bool? tanindi = null; // tanıma kapalı

                if (recognize && Classifier.IsTrained)
                {
                    using (var face = new Mat(clean, rect))
                    {
                        var sonuc = Classifier.Tani(face);
                        label = EtiketOlustur(sonuc);
                        tanindi = sonuc.Tanindi;
                        if (!sonuc.Tanindi) color = new MCvScalar(0, 0, 255);
                        else SonTanimalar.Add(sonuc);
                    }
                }

                SonYuzler.Add(new YuzCizimi(rect, tanindi.HasValue ? label : null, tanindi));
                if (KareyeCiz)
                {
                    CvInvoke.Rectangle(frame, rect, color, 2);
                    CvInvoke.PutText(frame, ToAscii(label), new Point(rect.X, Math.Max(rect.Y - 8, 15)),
                        FontFace.HersheySimplex, 0.8, color, 2);
                }
            }

            if (!biggest.IsEmpty)
                using (var roi = new Mat(clean, biggest))
                    lastFace = roi.Clone();
            }

            return faces.Length;
        }

        /// <summary>Yüzün üstüne yazılacak metni üretir.</summary>
        public string EtiketOlustur(TanimaSonucu sonuc)
        {
            if (sonuc.EnYakinEtiket == null) return Classifier_Train.Unknown;

            string uzaklik = sonuc.Mesafe.ToString("0");
            if (TestModu)
            {
                return sonuc.Tanindi
                    ? sonuc.EnYakinEtiket + " (" + uzaklik + ")"
                    : Classifier_Train.Unknown + " (" + sonuc.EnYakinEtiket + ", " + uzaklik + ")";
            }

            if (!sonuc.Tanindi) return Classifier_Train.Unknown;

            string ad = null;
            try { ad = AdCozucu?.Invoke(sonuc.EnYakinEtiket); }
            catch (Exception) { } // ad bulunamazsa numara gösterilir
            return (string.IsNullOrWhiteSpace(ad) ? sonuc.EnYakinEtiket : ad) + " (" + uzaklik + ")";
        }

        /// <summary>OpenCV'nin Hershey fontu Türkçe harfleri çizemez ("?" çıkar); en yakın ASCII harfe çevir.</summary>
        private static string ToAscii(string text)
        {
            const string tr = "çÇğĞıİöÖşŞüÜ";
            const string en = "cCgGiIoOsSuU";
            var chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                int k = tr.IndexOf(chars[i]);
                if (k >= 0) chars[i] = en[k];
                else if (chars[i] > 127) chars[i] = '?';
            }
            return new string(chars);
        }

        public void Dispose()
        {
            _cascade?.Dispose();
            Classifier?.Dispose();
        }
    }
}
