using System;
using System.Threading;
using System.Windows.Forms;

namespace Yoklama.Baslatici
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            // Aynı anda iki başlatıcı açılmasın (ikinci sunucu aynı portu açamaz)
            using (var kilit = new Mutex(true, "YoklamaSistemi.Baslatici", out bool ilk))
            {
                if (!ilk)
                {
                    MessageBox.Show("Yoklama Sistemi zaten çalışıyor. Saatin yanındaki simgeden yönetebilirsiniz.",
                        "Yoklama Sistemi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new BaslaticiForm());
            }
        }
    }
}
