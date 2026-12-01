namespace WindowsFormsApp56
{
    /// <summary>
    /// Bir yüz için tanıma sonucu. Eşik aşılsa da en yakın kişi ve uzaklık saklanır.
    /// </summary>
    public class TanimaSonucu
    {
        /// <summary>Model eğitilmemişse ya da sonuç alınamadıysa döner.</summary>
        public static readonly TanimaSonucu Bos = new TanimaSonucu(null, double.NaN, false);

        public TanimaSonucu(string enYakinEtiket, double mesafe, bool tanindi)
        {
            EnYakinEtiket = enYakinEtiket;
            Mesafe = mesafe;
            Tanindi = tanindi;
        }

        /// <summary>En yakın kişinin etiketi (öğrenci kaydında öğrenci no). Sonuç yoksa null.</summary>
        public string EnYakinEtiket { get; }

        /// <summary>LBPH uzaklığı: küçük = daha benzer. Sonuç yoksa NaN.</summary>
        public double Mesafe { get; }

        /// <summary>Mesafe eşiğin altında ya da eşitse true.</summary>
        public bool Tanindi { get; }
    }
}
