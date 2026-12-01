import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { panelServisi } from '../api/istemci';
import { raporServisi } from '../api/raporIstemci';
import type { DersRaporOgrenci, DersRaporu } from '../api/raporTipleri';
import type { Ders } from '../api/swagger-types';
import { DevamsizlikRozeti } from '../components/DevamsizlikRozeti';
import { useAuth } from '../context/AuthContext';
import { blobIndir } from '../utils/dosya';
import {
  DEVAMSIZLIK_SINIRI_YUZDE,
  devamsizlikDurumu,
  type DevamsizlikDurumu,
} from '../utils/raporAyarlari';
import { yuzdeBicimle } from '../utils/tarih';
import './RaporlarSayfasi.css';

type SiralamaSutunu = 'ogrenciNo' | 'adSoyad' | 'katildigi' | 'devamsizlik' | 'katilim' | 'durum';
type SiralamaYonu = 'artan' | 'azalan';

interface Siralama {
  sutun: SiralamaSutunu;
  yon: SiralamaYonu;
}

interface RaporSatiri extends DersRaporOgrenci {
  durum: DevamsizlikDurumu;
}

const VARSAYILAN_SIRALAMA: Siralama = { sutun: 'ogrenciNo', yon: 'artan' };

/** Durum sütununu sıralarken önem sırası: normal < yakın < aştı */
const DURUM_SIRASI: Record<DevamsizlikDurumu, number> = { normal: 0, yakin: 1, asti: 2 };

/** Öğrenci numaraları sabit uzunlukta rakamlardır; sıralı karşılaştırma sayısal sırayla aynıdır. */
function ogrenciNoKarsilastir(a: string, b: string): number {
  return a < b ? -1 : a > b ? 1 : 0;
}

function satirKarsilastir(a: RaporSatiri, b: RaporSatiri, sutun: SiralamaSutunu): number {
  switch (sutun) {
    case 'ogrenciNo':
      return ogrenciNoKarsilastir(a.ogrenciNo, b.ogrenciNo);
    case 'adSoyad':
      return a.adSoyad.localeCompare(b.adSoyad, 'tr');
    case 'katildigi':
      return a.katildigiOturumSayisi - b.katildigiOturumSayisi;
    case 'devamsizlik':
      return a.devamsizlikSayisi - b.devamsizlikSayisi;
    case 'katilim':
      return a.katilimYuzdesi - b.katilimYuzdesi;
    case 'durum':
      return DURUM_SIRASI[a.durum] - DURUM_SIRASI[b.durum];
  }
}

interface SiralanabilirBaslikProps {
  sutun: SiralamaSutunu;
  etiket: string;
  siralama: Siralama;
  onSirala: (sutun: SiralamaSutunu) => void;
}

function SiralanabilirBaslik({ sutun, etiket, siralama, onSirala }: SiralanabilirBaslikProps) {
  const aktif = siralama.sutun === sutun;
  return (
    <th aria-sort={aktif ? (siralama.yon === 'artan' ? 'ascending' : 'descending') : 'none'}>
      <button type="button" className="siralama-butonu" onClick={() => onSirala(sutun)}>
        {etiket}
        <span className="siralama-oku" aria-hidden="true">
          {aktif ? (siralama.yon === 'artan' ? '▲' : '▼') : ''}
        </span>
      </button>
    </th>
  );
}

export function RaporlarSayfasi() {
  const { ogretmen, token, veriKaynagi } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();

  const [dersler, setDersler] = useState<Ders[]>([]);
  const [derslerYukleniyor, setDerslerYukleniyor] = useState(true);
  const [rapor, setRapor] = useState<DersRaporu | null>(null);
  const [raporYukleniyor, setRaporYukleniyor] = useState(false);
  const [indiriliyor, setIndiriliyor] = useState(false);
  const [hata, setHata] = useState<string | null>(null);
  const [siralama, setSiralama] = useState<Siralama>(VARSAYILAN_SIRALAMA);

  const dersIdParam = searchParams.get('dersId');
  const istenenDersId = dersIdParam ? Number(dersIdParam) : Number.NaN;
  const seciliDers = dersler.find((d) => d.id === istenenDersId) ?? null;
  const seciliDersId = seciliDers?.id ?? null;

  const dersleriYukle = useCallback(async () => {
    if (!ogretmen) return;
    setDerslerYukleniyor(true);
    setHata(null);
    try {
      setDersler(await panelServisi.dersleriGetir(ogretmen.id, veriKaynagi, token));
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Ders listesi alınamadı.');
    } finally {
      setDerslerYukleniyor(false);
    }
  }, [ogretmen, veriKaynagi, token]);

  useEffect(() => {
    void dersleriYukle();
  }, [dersleriYukle]);

  // URL'de ders yoksa ya da öğretmenin dersi değilse ilk ders seçilir (geri tuşu geçmişini kirletmeden)
  useEffect(() => {
    if (derslerYukleniyor || dersler.length === 0 || seciliDers) return;
    setSearchParams({ dersId: String(dersler[0].id) }, { replace: true });
  }, [derslerYukleniyor, dersler, seciliDers, setSearchParams]);

  // Ders hızlı değiştirilirse geç gelen eski yanıt yeni dersin raporunun üstüne yazılmasın
  const sonIstekNo = useRef(0);

  const raporYukle = useCallback(async () => {
    if (!ogretmen || seciliDersId === null) return;
    const istekNo = ++sonIstekNo.current;
    setRaporYukleniyor(true);
    setHata(null);
    try {
      const sonuc = await raporServisi.dersRaporuGetir(seciliDersId, ogretmen.id, veriKaynagi, token);
      if (istekNo === sonIstekNo.current) setRapor(sonuc);
    } catch (err: unknown) {
      if (istekNo === sonIstekNo.current) {
        setRapor(null);
        setHata(err instanceof Error ? err.message : 'Rapor alınamadı.');
      }
    } finally {
      if (istekNo === sonIstekNo.current) setRaporYukleniyor(false);
    }
  }, [ogretmen, seciliDersId, veriKaynagi, token]);

  useEffect(() => {
    void raporYukle();
  }, [raporYukle]);

  const yenile = () => {
    void dersleriYukle();
    void raporYukle();
  };

  const dersSec = (dersId: number) => {
    setSearchParams({ dersId: String(dersId) });
  };

  const excelAktar = async () => {
    if (!ogretmen || !seciliDers) return;
    setIndiriliyor(true);
    setHata(null);
    try {
      const { blob, dosyaAdi } = await raporServisi.dersRaporuIndir(
        seciliDers.id,
        ogretmen.id,
        seciliDers.kod,
        veriKaynagi,
        token
      );
      blobIndir(blob, dosyaAdi);
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Rapor dosyası indirilemedi.');
    } finally {
      setIndiriliyor(false);
    }
  };

  const sirala = (sutun: SiralamaSutunu) => {
    setSiralama((onceki) =>
      onceki.sutun === sutun
        ? { sutun, yon: onceki.yon === 'artan' ? 'azalan' : 'artan' }
        : { sutun, yon: 'artan' }
    );
  };

  // Yenile'de mevcut rapor ekranda kalır; ders değiştiyse eski dersin raporu gösterilmez
  const gorunenRapor = rapor && rapor.dersId === seciliDersId ? rapor : null;

  const satirlar = useMemo<RaporSatiri[]>(() => {
    if (!gorunenRapor) return [];
    return gorunenRapor.ogrenciler.map((o) => ({
      ...o,
      durum: devamsizlikDurumu(o, gorunenRapor.toplamOturumSayisi),
    }));
  }, [gorunenRapor]);

  const siraliSatirlar = useMemo(() => {
    const yonCarpani = siralama.yon === 'artan' ? 1 : -1;
    return [...satirlar].sort(
      (a, b) =>
        satirKarsilastir(a, b, siralama.sutun) * yonCarpani ||
        ogrenciNoKarsilastir(a.ogrenciNo, b.ogrenciNo)
    );
  }, [satirlar, siralama]);

  const ozet = useMemo(() => {
    const ortalama =
      satirlar.length > 0
        ? satirlar.reduce((acc, s) => acc + s.katilimYuzdesi, 0) / satirlar.length
        : null;
    return {
      ortalama,
      yakinSayisi: satirlar.filter((s) => s.durum === 'yakin').length,
      astiSayisi: satirlar.filter((s) => s.durum === 'asti').length,
    };
  }, [satirlar]);

  const raporIcerigi = () => {
    if (derslerYukleniyor && dersler.length === 0) {
      return <div className="bos-durum">Dersler yükleniyor...</div>;
    }
    if (dersler.length === 0) {
      return hata ? null : <div className="bos-durum">Size tanımlı bir ders bulunmuyor.</div>;
    }
    if (!seciliDers) return null;
    const rapor = gorunenRapor;
    if (!rapor) {
      return raporYukleniyor ? <div className="bos-durum">Rapor yükleniyor...</div> : null;
    }

    const notSatiri = (
      <p className="alt-aciklama soluk-metin ince-metin">
        {`Yalnızca kapalı oturumlar sayılır; açık oturum bitirilince rapora girer. Devamsızlık sınırı %${DEVAMSIZLIK_SINIRI_YUZDE} (panel uyarısı).`}
      </p>
    );

    if (rapor.ogrenciler.length === 0) {
      return <div className="bos-durum">Bu derse kayıtlı öğrenci yok.</div>;
    }
    if (rapor.toplamOturumSayisi === 0) {
      return (
        <>
          {notSatiri}
          <div className="bos-durum">Bu ders için henüz bitirilmiş oturum yok.</div>
        </>
      );
    }

    return (
      <>
        <div className="ozet-kartlari">
          <div className="ozet-karti">
            <span className="ozet-etiket">Kapalı Oturum</span>
            <strong className="ozet-deger">{rapor.toplamOturumSayisi}</strong>
            <span className="ozet-alt">Rapora giren oturum sayısı</span>
          </div>
          <div className="ozet-karti ozet-yesil">
            <span className="ozet-etiket">Sınıf Ortalaması</span>
            <strong className="ozet-deger">{yuzdeBicimle(ozet.ortalama)}</strong>
            <span className="ozet-alt">Öğrencilerin katılım ortalaması</span>
          </div>
          <div className="ozet-karti ozet-uyari">
            <span className="ozet-etiket">Sınıra Yakın</span>
            <strong className="ozet-deger">{ozet.yakinSayisi}</strong>
            <span className="ozet-alt">Öğrenci</span>
          </div>
          <div className="ozet-karti ozet-kirmizi">
            <span className="ozet-etiket">Sınırı Aşan</span>
            <strong className="ozet-deger">{ozet.astiSayisi}</strong>
            <span className="ozet-alt">Öğrenci</span>
          </div>
        </div>

        {notSatiri}

        <section className="kart">
          <div className="tablo-sarmalayici">
            <table className="veri-tablosu">
              <thead>
                <tr>
                  <SiralanabilirBaslik sutun="ogrenciNo" etiket="Öğrenci No" siralama={siralama} onSirala={sirala} />
                  <SiralanabilirBaslik sutun="adSoyad" etiket="Ad Soyad" siralama={siralama} onSirala={sirala} />
                  <SiralanabilirBaslik sutun="katildigi" etiket="Katıldığı" siralama={siralama} onSirala={sirala} />
                  <SiralanabilirBaslik sutun="devamsizlik" etiket="Devamsızlık" siralama={siralama} onSirala={sirala} />
                  <SiralanabilirBaslik sutun="katilim" etiket="Katılım" siralama={siralama} onSirala={sirala} />
                  <SiralanabilirBaslik sutun="durum" etiket="Durum" siralama={siralama} onSirala={sirala} />
                </tr>
              </thead>
              <tbody>
                {siraliSatirlar.map((s) => (
                  <tr key={s.ogrenciId}>
                    <td className="mono">{s.ogrenciNo}</td>
                    <td>
                      <Link
                        to={`/raporlar/ders/${rapor.dersId}/ogrenci/${s.ogrenciId}`}
                        className="tablo-link"
                      >
                        {s.adSoyad}
                      </Link>
                    </td>
                    <td>
                      {s.katildigiOturumSayisi} / {rapor.toplamOturumSayisi}
                    </td>
                    <td>{s.devamsizlikSayisi}</td>
                    <td>
                      <div className="katilim-hucre">
                        <div className="katilim-ust">
                          <strong>{yuzdeBicimle(s.katilimYuzdesi)}</strong>
                        </div>
                        <div className="ilerleme-cubugu" aria-hidden="true">
                          <div
                            className="ilerleme-dolgu"
                            style={{ width: `${Math.min(100, Math.max(0, s.katilimYuzdesi))}%` }}
                          />
                        </div>
                      </div>
                    </td>
                    <td>
                      <DevamsizlikRozeti durum={s.durum} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      </>
    );
  };

  return (
    <div className="sayfa-kapsayici">
      <div className="sayfa-baslik-satiri">
        <div>
          <h1>Devamsızlık Raporu</h1>
          <p className="alt-aciklama">
            {seciliDers ? (
              <>
                <span className="ders-kod-rozeti">{seciliDers.kod}</span> {seciliDers.ad}
              </>
            ) : (
              'Derslerinizin devam durumunu inceleyin ve Excel olarak dışa aktarın.'
            )}
          </p>
        </div>

        {dersler.length > 0 && (
          <div className="rapor-aksiyonlari">
            <div className="rapor-aksiyon-butonlari">
              <button
                type="button"
                className="buton buton-ikincil"
                onClick={yenile}
                disabled={derslerYukleniyor || raporYukleniyor}
              >
                Yenile
              </button>
              <button
                type="button"
                className="buton buton-birincil"
                onClick={() => void excelAktar()}
                disabled={!seciliDers || indiriliyor}
              >
                {indiriliyor ? 'Hazırlanıyor...' : "Excel'e Aktar"}
              </button>
            </div>
            {veriKaynagi === 'mock' && (
              <span className="soluk-metin ince-metin">Sahte veri modunda CSV olarak indirilir.</span>
            )}
          </div>
        )}
      </div>

      {hata && (
        <div className="uyari uyari-hata" role="alert">
          {hata}
        </div>
      )}

      {dersler.length > 0 && (
        <div className="filtre-satiri">
          {dersler.map((ders) => (
            <button
              key={ders.id}
              type="button"
              className={`filtre-cip ${seciliDersId === ders.id ? 'aktif' : ''}`}
              onClick={() => dersSec(ders.id)}
            >
              {ders.kod} — {ders.ad}
            </button>
          ))}
        </div>
      )}

      {raporIcerigi()}
    </div>
  );
}
