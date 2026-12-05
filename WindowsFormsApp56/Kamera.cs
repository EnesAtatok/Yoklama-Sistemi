using System;
using Emgu.CV;

namespace WindowsFormsApp56
{
    /// <summary>Kamerayı işletim sistemine uygun yolla açar (ana ekran ve kayıt ekranı aynı yolu kullanır).</summary>
    public static class Kamera
    {
        /// <summary>
        /// 0 numaralı kamerayı açar; açılamazsa null. Windows'ta DirectShow, macOS'ta AVFoundation denenir,
        /// olmazsa OpenCV'nin seçtiği arka uç. Arayüz iş parçacığından çağrılmalı: macOS kamera izni
        /// penceresi ana iş parçacığında açılır.
        /// </summary>
        public static VideoCapture Ac()
        {
            var tercih = OperatingSystem.IsWindows() ? VideoCapture.API.DShow
                       : OperatingSystem.IsMacOS() ? VideoCapture.API.AVFoundation
                       : VideoCapture.API.Any;
            return Dene(tercih) ?? (tercih != VideoCapture.API.Any ? Dene(VideoCapture.API.Any) : null);
        }

        /// <summary>Kamera açılamayınca kullanıcıya gösterilecek açıklama.</summary>
        public static string AcilamadiMesaji =>
            OperatingSystem.IsMacOS()
                ? "Kamera açılamadı.\n\nmacOS ilk seferde kamera izni ister. İzin verilmediyse: Sistem Ayarları → " +
                  "Gizlilik ve Güvenlik → Kamera'da programı başlatan uygulamaya (ör. Terminal) izin verin, " +
                  "programı kapatıp yeniden açın.\n\nBaşka bir uygulama kamerayı kullanıyor da olabilir."
                : "Kamera açılamadı. Başka bir uygulama kamerayı kullanıyor olabilir.";

        private static VideoCapture Dene(VideoCapture.API api)
        {
            try
            {
                var cap = new VideoCapture(0, api);
                if (cap.IsOpened) return cap;
                cap.Dispose();
            }
            catch (Exception) { }
            return null;
        }
    }
}
