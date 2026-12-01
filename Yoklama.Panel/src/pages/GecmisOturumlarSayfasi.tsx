import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { panelServisi } from '../api/istemci';
import type { Ders, OturumDetayi } from '../api/swagger-types';
import { useAuth } from '../context/AuthContext';
import { saatDakikaBicimle, uzunTarihBicimle, yuzdeBicimle } from '../utils/tarih';

export function GecmisOturumlarSayfasi() {
  const { ogretmen, token, veriKaynagi } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();

  const seciliDersParam = searchParams.get('dersId');
  const seciliDersId = seciliDersParam ? Number(seciliDersParam) : undefined;

  const [dersler, setDersler] = useState<Ders[]>([]);
  const [oturumlar, setOturumlar] = useState<OturumDetayi[]>([]);
  const [yukleniyor, setYukleniyor] = useState(true);
  const [hata, setHata] = useState<string | null>(null);

  const verileriYukle = useCallback(async () => {
    if (!ogretmen) return;
    setYukleniyor(true);
    setHata(null);
    try {
      const [dersListesi, oturumDetaylari] = await Promise.all([
        panelServisi.dersleriGetir(ogretmen.id, veriKaynagi, token),
        panelServisi.gecmisOturumDetaylariniListele(
          ogretmen.id,
          veriKaynagi,
          token,
          seciliDersId && !Number.isNaN(seciliDersId) ? seciliDersId : undefined
        ),
      ]);
      setDersler(dersListesi);
      setOturumlar(oturumDetaylari);
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Oturum geçmişi yüklenemedi.');
    } finally {
      setYukleniyor(false);
    }
  }, [ogretmen, veriKaynagi, token, seciliDersId]);

  useEffect(() => {
    void verileriYukle();
  }, [verileriYukle]);

  const dersFiltresiDegistir = (yeniDersId?: number) => {
    if (!yeniDersId) {
      setSearchParams({});
    } else {
      setSearchParams({ dersId: String(yeniDersId) });
    }
  };

  const genelOzet = useMemo(() => {
    const toplamOturum = oturumlar.length;
    const toplamBeklenen = oturumlar.reduce((acc, o) => acc + o.toplamOgrenci, 0);
    const toplamGelen = oturumlar.reduce((acc, o) => acc + o.gelenSayisi, 0);
    const toplamKamera = oturumlar.reduce((acc, o) => acc + o.kameraSayisi, 0);
    const toplamElle = oturumlar.reduce((acc, o) => acc + o.elleSayisi, 0);
    const ortalamaKatilim =
      toplamBeklenen > 0 ? Math.round((toplamGelen / toplamBeklenen) * 1000) / 10 : null;

    return { toplamOturum, ortalamaKatilim, toplamKamera, toplamElle };
  }, [oturumlar]);

  return (
    <div className="sayfa-kapsayici">
      <div className="sayfa-baslik-satiri">
        <div>
          <h1>Geçmiş ve Aktif Oturumlar</h1>
          <p className="alt-aciklama">
            Derslerinizin geçmiş yoklama kayıtlarını inceleyin veya yanlış kayıtları elle düzeltin.
          </p>
        </div>
        <button
          type="button"
          className="buton buton-ikincil"
          onClick={() => void verileriYukle()}
          disabled={yukleniyor}
        >
          Yenile
        </button>
      </div>

      {hata && (
        <div className="uyari uyari-hata" role="alert">
          {hata}
        </div>
      )}

      <div className="filtre-satiri">
        <button
          type="button"
          className={`filtre-cip ${!seciliDersId ? 'aktif' : ''}`}
          onClick={() => dersFiltresiDegistir(undefined)}
        >
          Tüm Dersler
        </button>
        {dersler.map((ders) => (
          <button
            key={ders.id}
            type="button"
            className={`filtre-cip ${seciliDersId === ders.id ? 'aktif' : ''}`}
            onClick={() => dersFiltresiDegistir(ders.id)}
          >
            {ders.kod} — {ders.ad}
          </button>
        ))}
      </div>

      {!yukleniyor && oturumlar.length > 0 && (
        <div className="ozet-kartlari">
          <div className="ozet-karti">
            <span className="ozet-etiket">Listelenen Oturum</span>
            <strong className="ozet-deger">{genelOzet.toplamOturum}</strong>
            <span className="ozet-alt">Toplam ders oturumu</span>
          </div>
          <div className="ozet-karti ozet-yesil">
            <span className="ozet-etiket">Genel Katılım</span>
            <strong className="ozet-deger">{yuzdeBicimle(genelOzet.ortalamaKatilim)}</strong>
            <span className="ozet-alt">Tüm oturumların ortalaması</span>
          </div>
          <div className="ozet-karti">
            <span className="ozet-etiket">Kamera Kaydı</span>
            <strong className="ozet-deger">{genelOzet.toplamKamera}</strong>
            <span className="ozet-alt">Yüz tanıma ile alındı</span>
          </div>
          <div className="ozet-karti">
            <span className="ozet-etiket">Elle Kayıt</span>
            <strong className="ozet-deger">{genelOzet.toplamElle}</strong>
            <span className="ozet-alt">Öğretmen tarafından işaretlendi</span>
          </div>
        </div>
      )}

      {yukleniyor ? (
        <div className="bos-durum">Oturumlar yükleniyor...</div>
      ) : oturumlar.length === 0 ? (
        <div className="bos-durum">Seçili kriterlere uygun yoklama oturumu bulunamadı.</div>
      ) : (
        <section className="kart">
          <div className="tablo-sarmalayici">
            <table className="veri-tablosu">
              <thead>
                <tr>
                  <th>Oturum</th>
                  <th>Ders</th>
                  <th>Tarih ve Saat</th>
                  <th>Durum</th>
                  <th>Katılım Özeti</th>
                  <th className="sag-hizali">İşlem</th>
                </tr>
              </thead>
              <tbody>
                {oturumlar.map((item) => {
                  const acikMi = item.oturum.durum === 'acik';
                  return (
                    <tr key={item.oturum.id}>
                      <td className="mono">#{item.oturum.id}</td>
                      <td>
                        <div className="ders-hucre">
                          <span className="ders-kod-rozeti">{item.ders.kod}</span>
                          <span>{item.ders.ad}</span>
                        </div>
                      </td>
                      <td>
                        <div className="tarih-hucre">
                          <span>{uzunTarihBicimle(item.oturum.baslangic)}</span>
                          <span className="soluk-metin mono">
                            {saatDakikaBicimle(item.oturum.baslangic)} –{' '}
                            {item.oturum.bitis ? saatDakikaBicimle(item.oturum.bitis) : 'Devam ediyor'}
                          </span>
                        </div>
                      </td>
                      <td>
                        {acikMi ? (
                          <span className="durum-rozeti durum-acik">Açık</span>
                        ) : (
                          <span className="durum-rozeti durum-kapali">Kapalı</span>
                        )}
                      </td>
                      <td>
                        <div className="katilim-hucre">
                          <div className="katilim-ust">
                            <strong>
                              {item.gelenSayisi} / {item.toplamOgrenci}
                            </strong>
                            <span>{yuzdeBicimle(item.katilimYuzdesi)}</span>
                          </div>
                          <div className="ilerleme-cubugu" aria-hidden="true">
                            <div
                              className="ilerleme-dolgu"
                              style={{ width: `${Math.min(100, item.katilimYuzdesi)}%` }}
                            />
                          </div>
                          <span className="soluk-metin ince-metin">
                            Kamera: {item.kameraSayisi} · Elle: {item.elleSayisi}
                          </span>
                        </div>
                      </td>
                      <td className="sag-hizali">
                        {acikMi ? (
                          <Link
                            to={`/oturumlar/${item.oturum.id}/canli`}
                            className="buton buton-birincil buton-kucuk"
                          >
                            Canlı Ekran
                          </Link>
                        ) : (
                          <Link
                            to={`/oturumlar/${item.oturum.id}`}
                            className="buton buton-ikincil buton-kucuk"
                          >
                            Detay / Düzenle
                          </Link>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </section>
      )}
    </div>
  );
}
