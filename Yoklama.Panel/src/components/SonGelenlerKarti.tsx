import { useMemo } from 'react';
import type { OgrenciYoklamaSatiri } from '../api/swagger-types';
import { saatDakikaBicimle } from '../utils/tarih';
import { Avatar } from './Avatar';

interface SonGelenlerKartiProps {
  ogrenciler: OgrenciYoklamaSatiri[];
  vurgulananOgrenciId?: number | null;
  /** En fazla kaç kişi listelensin. */
  sinir?: number;
}

/** Oturuma gelenler, en yeni en üstte (kamera uygulamasındaki "Son gelenler" kartının eşi). */
export function SonGelenlerKarti({ ogrenciler, vurgulananOgrenciId = null, sinir = 8 }: SonGelenlerKartiProps) {
  const gelenler = useMemo(
    () =>
      ogrenciler
        .filter((o) => o.geldi && o.zaman)
        .sort((a, b) => new Date(b.zaman as string).getTime() - new Date(a.zaman as string).getTime()),
    [ogrenciler]
  );
  const gosterilen = gelenler.slice(0, sinir);

  return (
    <section className="kart son-gelenler-karti">
      <div className="kart-kucuk-baslik">
        <span>SON GELENLER</span>
        {gelenler.length > sinir && <span className="soluk-metin">+{gelenler.length - sinir} kişi daha</span>}
      </div>

      {gosterilen.length === 0 ? (
        <p className="son-gelenler-bos">
          Henüz kimse gelmedi.
          <br />
          Kamera tanıdıkça öğrenciler burada görünür.
        </p>
      ) : (
        <ul className="son-gelenler-listesi">
          {gosterilen.map((o) => (
            <li key={o.ogrenciId} className={vurgulananOgrenciId === o.ogrenciId ? 'yeni' : undefined}>
              <Avatar adSoyad={o.adSoyad} ogrenciNo={o.ogrenciNo} />
              <div className="son-gelen-metin">
                <strong>{o.adSoyad}</strong>
                <span className="mono">{o.ogrenciNo}</span>
              </div>
              <div className="son-gelen-sag">
                <span className="mono">{saatDakikaBicimle(o.zaman as string)}</span>
                <span className={`kaynak-noktasi ${o.kaynak === 'elle' ? 'elle' : 'kamera'}`}>
                  {o.kaynak === 'elle' ? 'Elle' : 'Kamera'}
                </span>
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
