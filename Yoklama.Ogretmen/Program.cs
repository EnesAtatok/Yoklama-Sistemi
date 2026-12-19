using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Yoklama.Arayuz;

namespace Yoklama.Ogretmen
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args) => TemaliUygulama.Calistir<OgretmenUygulamasi>(args);
    }

    /// <summary>Giriş → Derslerim (müdürse müdür paneli); "Çıkış Yap" ya da süresi dolan oturum tekrar girişe döner.</summary>
    public class OgretmenUygulamasi : TemaliUygulama
    {
        protected override void IlkPencereyiAc(IClassicDesktopStyleApplicationLifetime masaustu)
        {
            // Giriş ile ders ekranı arasında hiç pencere açık olmayan an var; program akış bitince kapanır
            masaustu.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _ = AkisAsync(masaustu);
        }

        private static async Task AkisAsync(IClassicDesktopStyleApplicationLifetime masaustu)
        {
            var istemci = new OgretmenIstemcisi(OgretmenIstemcisi.AdresiOku(AppContext.BaseDirectory));
            try
            {
                while (true)
                {
                    var giris = new GirisPenceresi(istemci);
                    masaustu.MainWindow = giris;
                    if (!await giris.SonucAsync()) return;

                    // Müdür: öğretmen ve ders yönetimi. Öğretmen: Derslerim.
                    SonucluPencere<PencereSonucu> ana = istemci.MudurMu
                        ? new MudurPenceresi(istemci)
                        : new DerslerPenceresi(istemci);
                    masaustu.MainWindow = ana;
                    if (await ana.SonucAsync() != PencereSonucu.YenidenGiris) return;

                    istemci.CikisYap();
                }
            }
            finally
            {
                istemci.Dispose();
                masaustu.Shutdown();
            }
        }
    }

    /// <summary>Ders ve oturum ekranlarının kapanış nedeni.</summary>
    public enum PencereSonucu
    {
        /// <summary>Kullanıcı kapattı ya da geri döndü.</summary>
        Kapandi,
        /// <summary>Çıkış yapıldı ya da oturum süresi doldu: giriş ekranına dönülür.</summary>
        YenidenGiris
    }
}
