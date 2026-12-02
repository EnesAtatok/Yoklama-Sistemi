using System;
using System.Windows.Forms;

namespace Yoklama.Ogretmen
{
    static class Program
    {
        /// <summary>Giriş → Derslerim; "Çıkış Yap" ya da süresi dolan oturum tekrar girişe döner.</summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            using (var istemci = new OgretmenIstemcisi(OgretmenIstemcisi.AdresiOku(AppDomain.CurrentDomain.BaseDirectory)))
            {
                while (true)
                {
                    using (var giris = new GirisForm(istemci))
                        if (giris.ShowDialog() != DialogResult.OK) return;

                    using (var dersler = new DerslerForm(istemci))
                        if (dersler.ShowDialog() != DialogResult.Retry) return;

                    istemci.CikisYap();
                }
            }
        }
    }
}
