using System;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Yoklama.Arayuz;

namespace WindowsFormsApp56
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args) => TemaliUygulama.Calistir<KameraUygulamasi>(args);
    }

    public class KameraUygulamasi : TemaliUygulama
    {
        protected override void IlkPencereyiAc(IClassicDesktopStyleApplicationLifetime masaustu)
        {
            // Ayarlar penceresi kapatılınca gizlenir (yok olmaz); program ana pencereyle birlikte kapanır
            masaustu.ShutdownMode = ShutdownMode.OnMainWindowClose;
            masaustu.MainWindow = new AnaPencere();
        }
    }
}
