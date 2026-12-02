import { useMemo, useState } from 'react';
import type { OgrenciYoklamaSatiri } from '../api/swagger-types';
import { gecikmeDakikasiHesapla, tamSaatBicimle } from '../utils/tarih';
import { Avatar } from './Avatar';

type FiltreSecenegi = 'tumu' | 'gelmedi' | 'geldi' | 'elle' | 'rizasiz';

interface YoklamaTablosuProps {
  ogrenciler: OgrenciYoklamaSatiri[];
  oturumBaslangic: string;
  vurgulananOgrenciId?: number | null;
  islemdekiOgrenciId: number | null;
  onElleDuzelt: (ogrenci: OgrenciYoklamaSatiri, yeniGeldiDurumu: boolean) => void;
}

export function YoklamaTablosu({
  ogrenciler,
  oturumBaslangic,
  vurgulananOgrenciId = null,
  islemdekiOgrenciId,
  onElleDuzelt,
}: YoklamaTablosuProps) {
  const [arama, setArama] = useState('');
  const [filtre, setFiltre] = useState<FiltreSecenegi>('tumu');

  const sayilar = useMemo(() => {
    const geldi = ogrenciler.filter((o) => o.geldi).length;
    const gelmedi = ogrenciler.length - geldi;
    const elle = ogrenciler.filter((o) => o.geldi && o.kaynak === 'elle').length;
    const rizasiz = ogrenciler.filter((o) => o.rizaTarihi === null).length;
    return { tumu: ogrenciler.length, geldi, gelmedi, elle, rizasiz };
  }, [ogrenciler]);

  const filtrelenmis = useMemo(() => {
    const aranan = arama.trim().toLocaleLowerCase('tr-TR');
    return ogrenciler.filter((ogr) => {
      if (filtre === 'geldi' && !ogr.geldi) return false;
      if (filtre === 'gelmedi' && ogr.geldi) return false;
      if (filtre === 'elle' && (!ogr.geldi || ogr.kaynak !== 'elle')) return false;
      if (filtre === 'rizasiz' && ogr.rizaTarihi !== null) return false;

      if (!aranan) return true;
      return (
        ogr.ogrenciNo.toLocaleLowerCase('tr-TR').includes(aranan) ||
        ogr.adSoyad.toLocaleLowerCase('tr-TR').includes(aranan)
      );
    });
  }, [ogrenciler, arama, filtre]);

  return (
    <section className="kart">
      <div className="tablo-ust-cubuk">
        <div className="filtre-sekmeleri" role="tablist" aria-label="Öğrenci durum filtresi">
          <button
            type="button"
            className={`filtre-cip ${filtre === 'tumu' ? 'aktif' : ''}`}
            onClick={() => setFiltre('tumu')}
          >
            Tümü ({sayilar.tumu})
          </button>
          <button
            type="button"
            className={`filtre-cip ${filtre === 'gelmedi' ? 'aktif' : ''}`}
            onClick={() => setFiltre('gelmedi')}
          >
            Gelmedi ({sayilar.gelmedi})
          </button>
          <button
            type="button"
            className={`filtre-cip ${filtre === 'geldi' ? 'aktif' : ''}`}
            onClick={() => setFiltre('geldi')}
          >
            Geldi ({sayilar.geldi})
          </button>
          <button
            type="button"
            className={`filtre-cip ${filtre === 'elle' ? 'aktif' : ''}`}
            onClick={() => setFiltre('elle')}
          >
            Elle İşaretlenen ({sayilar.elle})
          </button>
          {sayilar.rizasiz > 0 && (
            <button
              type="button"
              className={`filtre-cip ${filtre === 'rizasiz' ? 'aktif' : ''}`}
              onClick={() => setFiltre('rizasiz')}
            >
              KVKK Rızasız ({sayilar.rizasiz})
            </button>
          )}
        </div>

        <div className="arama-kutusu">
          <input
            type="search"
            className="form-girdi"
            placeholder="Öğrenci no veya ad soyad ara..."
            value={arama}
            onChange={(e) => setArama(e.target.value)}
            aria-label="Öğrenci ara"
          />
        </div>
      </div>

      <div className="tablo-sarmalayici">
        <table className="veri-tablosu">
          <thead>
            <tr>
              <th>Öğrenci No</th>
              <th>Ad Soyad</th>
              <th>Durum</th>
              <th>Saat</th>
              <th>Kaynak / Mesafe</th>
              <th className="sag-hizali">Elle Düzeltme</th>
            </tr>
          </thead>
          <tbody>
            {filtrelenmis.length === 0 ? (
              <tr>
                <td colSpan={6} className="tablo-bos-hucre">
                  Seçili filtreye uygun öğrenci bulunamadı.
                </td>
              </tr>
            ) : (
              filtrelenmis.map((ogr) => {
                const islemde = islemdekiOgrenciId === ogr.ogrenciId;
                const vurgulanan = vurgulananOgrenciId === ogr.ogrenciId;
                const gecikmeDk = gecikmeDakikasiHesapla(oturumBaslangic, ogr.zaman);

                return (
                  <tr
                    key={ogr.ogrenciId}
                    className={`${ogr.geldi ? 'satir-geldi' : 'satir-gelmedi'} ${
                      vurgulanan ? 'satir-yeni-geldi' : ''
                    }`}
                  >
                    <td className="mono">{ogr.ogrenciNo}</td>
                    <td>
                      <div className="ogrenci-hucre">
                        <Avatar adSoyad={ogr.adSoyad} ogrenciNo={ogr.ogrenciNo} boyut={30} />
                        <span className="ogrenci-isim">{ogr.adSoyad}</span>
                        {ogr.rizaTarihi === null && (
                          <span
                            className="rozet rozet-uyari rozet-ince"
                            title="Bu öğrenci KVKK yüz tanıma rızası vermediği için yalnızca elle yoklamaya alınabilir."
                          >
                            KVKK Rızası Yok
                          </span>
                        )}
                      </div>
                    </td>
                    <td>
                      {ogr.geldi ? (
                        <span className="rozet rozet-yesil">Geldi</span>
                      ) : (
                        <span className="rozet rozet-kirmizi">Gelmedi</span>
                      )}
                    </td>
                    <td>
                      {ogr.zaman ? (
                        <div className="zaman-hucre">
                          <span className="mono">{tamSaatBicimle(ogr.zaman)}</span>
                          {gecikmeDk !== null && gecikmeDk > 0 && (
                            <span className="gecikme-etiketi">+{gecikmeDk} dk</span>
                          )}
                        </div>
                      ) : (
                        <span className="soluk-metin">—</span>
                      )}
                    </td>
                    <td>
                      {!ogr.geldi ? (
                        <span className="soluk-metin">—</span>
                      ) : ogr.kaynak === 'elle' ? (
                        <span className="rozet rozet-mavi">Elle</span>
                      ) : (
                        <span className="rozet rozet-mor">
                          Kamera
                          {ogr.mesafe !== null
                            ? ` (${ogr.mesafe.toLocaleString('tr-TR', {
                                minimumFractionDigits: 1,
                                maximumFractionDigits: 1,
                              })})`
                            : ''}
                        </span>
                      )}
                    </td>
                    <td className="sag-hizali">
                      {ogr.geldi ? (
                        <button
                          type="button"
                          className="buton buton-ikincil buton-kucuk"
                          disabled={islemde}
                          onClick={() => onElleDuzelt(ogr, false)}
                          title="Yanlış tanımayı veya işaretlemeyi geri alır"
                        >
                          {islemde ? 'İşleniyor...' : 'Geri Al (Gelmedi)'}
                        </button>
                      ) : (
                        <button
                          type="button"
                          className="buton buton-elle buton-kucuk"
                          disabled={islemde}
                          onClick={() => onElleDuzelt(ogr, true)}
                          title="Öğrenciyi elle 'Geldi' olarak kaydeder"
                        >
                          {islemde ? 'İşleniyor...' : 'Geldi İşaretle'}
                        </button>
                      )}
                    </td>
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
      </div>
    </section>
  );
}
