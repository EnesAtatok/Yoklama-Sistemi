using System.Threading.Tasks;
using Avalonia.Controls;

namespace Yoklama.Ogretmen
{
    /// <summary>
    /// Kapanırken bir sonuç bırakan üst düzey pencere (giriş, Derslerim). <see cref="SonucAsync"/> pencereyi
    /// açar ve kapanınca sonucu döndürür; pencere X ile kapatılırsa sonuç varsayılan değerdir.
    /// </summary>
    public abstract class SonucluPencere<T> : Window
    {
        private readonly TaskCompletionSource<T> _sonuc = new TaskCompletionSource<T>();
        private T _deger;

        protected SonucluPencere()
        {
            Closed += (s, e) => _sonuc.TrySetResult(_deger);
        }

        public Task<T> SonucAsync()
        {
            Show();
            return _sonuc.Task;
        }

        /// <summary>Pencereyi verilen sonuçla kapatır.</summary>
        protected void Bitir(T sonuc)
        {
            _deger = sonuc;
            Close();
        }
    }
}
