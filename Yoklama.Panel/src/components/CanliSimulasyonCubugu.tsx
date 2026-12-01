import { useEffect, useMemo, useState } from 'react';
import { panelServisi } from '../api/istemci';
import type { OgrenciYoklamaSatiri } from '../api/swagger-types';

interface CanliSimulasyonCubuguProps {
  oturumId: number;
  ogrenciler: OgrenciYoklamaSatiri[];
}

export function CanliSimulasyonCubugu({ oturumId, ogrenciler }: CanliSimulasyonCubuguProps) {
  const [otomatikAcik, setOtomatikAcik] = useState(false);
  const [seciliOgrenciId, setSeciliOgrenciId] = useState<string>('');
  const [uyari, setUyari] = useState<string | null>(null);

  // Kamera yalnızca KVKK rızası olan ve henüz gelmemiş öğrencileri tanıyabilir
  const uygunAdaylar = useMemo(
    () => ogrenciler.filter((o) => !o.geldi && o.rizaTarihi !== null),
    [ogrenciler]
  );

  useEffect(() => {
    if (!otomatikAcik) return;
    if (uygunAdaylar.length === 0) {
      setOtomatikAcik(false);
      return;
    }

    const zamanlayici = window.setInterval(() => {
      const sonuc = panelServisi.mockKameraTanimasiSimuleEt(oturumId);
      if (!sonuc) {
        setOtomatikAcik(false);
      }
    }, 2800);

    return () => window.clearInterval(zamanlayici);
  }, [otomatikAcik, oturumId, uygunAdaylar.length]);

  const rastgeleTanit = () => {
    setUyari(null);
    const sonuc = panelServisi.mockKameraTanimasiSimuleEt(oturumId);
    if (!sonuc) {
      setUyari('Kameradan tanınabilecek (KVKK rızalı ve henüz gelmemiş) öğrenci kalmadı.');
    }
  };

  const seciliOgrenciyiTanit = () => {
    if (!seciliOgrenciId) return;
    setUyari(null);
    const sonuc = panelServisi.mockKameraTanimasiSimuleEt(oturumId, Number(seciliOgrenciId));
    setSeciliOgrenciId('');
    if (!sonuc) {
      setUyari('Seçili öğrenci zaten yoklamada kayıtlı veya KVKK rızası bulunmuyor.');
    }
  };

  return (
    <div className="simulasyon-cubugu">
      <div className="simulasyon-sol">
        <span className="rozet rozet-mor">Sahte Veri Test Aracı</span>
        <p>
          Sunucu ve kamera olmadan <code>YoklamaAlindi</code> (SignalR) canlı akışını test edin.
          KVKK rızası olmayan öğrenciler yalnızca tablodan <strong>Elle</strong> işaretlenebilir.
        </p>
      </div>

      <div className="simulasyon-kontroller">
        <button
          type="button"
          className="buton buton-ikincil buton-kucuk"
          disabled={uygunAdaylar.length === 0}
          onClick={rastgeleTanit}
        >
          1 Öğrenci Tanıt (Kamera)
        </button>

        <button
          type="button"
          className={`buton buton-kucuk ${otomatikAcik ? 'buton-tehlike' : 'buton-birincil'}`}
          disabled={!otomatikAcik && uygunAdaylar.length === 0}
          onClick={() => setOtomatikAcik((onceki) => !onceki)}
        >
          {otomatikAcik ? 'Otomatik Akışı Durdur' : 'Otomatik Akış Başlat (3 sn)'}
        </button>

        <div className="simulasyon-secici">
          <select
            className="form-girdi form-girdi-kucuk"
            value={seciliOgrenciId}
            onChange={(e) => setSeciliOgrenciId(e.target.value)}
            aria-label="Kamerada tanınacak öğrenciyi seç"
          >
            <option value="">Belirli öğrenci seç ({uygunAdaylar.length} aday)...</option>
            {uygunAdaylar.map((aday) => (
              <option key={aday.ogrenciId} value={aday.ogrenciId}>
                {aday.ogrenciNo} — {aday.adSoyad}
              </option>
            ))}
          </select>
          <button
            type="button"
            className="buton buton-ikincil buton-kucuk"
            disabled={!seciliOgrenciId}
            onClick={seciliOgrenciyiTanit}
          >
            Gönder
          </button>
        </div>
      </div>

      {uyari && <div className="simulasyon-uyari">{uyari}</div>}
    </div>
  );
}
