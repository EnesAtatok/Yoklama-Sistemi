using System;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Yoklama.Arayuz;

namespace Yoklama.Baslatici
{
    static class Program
    {
        /// <summary>Aynı anda iki başlatıcı açılmasın (ikinci sunucu aynı portu açamaz).</summary>
        internal static bool IlkKopya { get; private set; }

        [STAThread]
        static int Main(string[] args)
        {
            using (new Mutex(true, "YoklamaSistemi.Baslatici", out bool ilk))
            {
                IlkKopya = ilk;
                return TemaliUygulama.Calistir<BaslaticiUygulamasi>(args);
            }
        }
    }

    public class BaslaticiUygulamasi : TemaliUygulama
    {
        protected override void IlkPencereyiAc(IClassicDesktopStyleApplicationLifetime masaustu)
        {
            // Pencere gizlenip simgeye inince program çalışmaya devam eder; "Hepsini kapat" ile biter
            masaustu.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            if (!Program.IlkKopya)
            {
                _ = ZatenCalisiyorAsync(masaustu);
                return;
            }
            masaustu.MainWindow = new BaslaticiPenceresi(masaustu);
            masaustu.MainWindow.Show();
        }

        private static async System.Threading.Tasks.Task ZatenCalisiyorAsync(IClassicDesktopStyleApplicationLifetime masaustu)
        {
            await Mesaj.Goster(null,
                "Yoklama Sistemi zaten çalışıyor. " +
                (OperatingSystem.IsMacOS() ? "Menü çubuğundaki simgeden yönetebilirsiniz." : "Saatin yanındaki simgeden yönetebilirsiniz."),
                "Yoklama Sistemi");
            masaustu.Shutdown();
        }
    }
}
