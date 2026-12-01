import { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { panelServisi } from '../api/istemci';
import type { DersOzeti, Ogrenci } from '../api/swagger-types';
import { useAuth } from '../context/AuthContext';
import { kisaTarihBicimle, saatDakikaBicimle, yuzdeBicimle } from '../utils/tarih';

export function DerslerSayfasi() {
  const { ogretmen, token, veriKaynagi } = useAuth();
  const navigate = useNavigate();

  const [dersler, setDersler] = useState<DersOzeti[]>([]);
  const [yukleniyor, setYukleniyor] = useState(true);
  const [hata, setHata] = useState<string | null>(null);
  const [islemDersId, setIslemDersId] = useState<number | null>(null);

  // Öğrenci listesi çekmecesi/modal durumu
  const [seciliDers, setSeciliDers] = useState<DersOzeti | null>(null);
  const [dersOgrencileri, setDersOgrencileri] = useState<Ogrenci[]>([]);
  const [ogrenciYukleniyor, setOgrenciYukleniyor] = useState(false);
  const [eklenecekNo, setEklenecekNo] = useState('');
  const [ogrenciIslemde, setOgrenciIslemde] = useState(false);
  const [modalMesaj, setModalMesaj] = useState<{ tur: 'hata' | 'basari'; metin: string } | null>(
    null
  );

  const verileriYukle = useCallback(async () => {
    if (!ogretmen) return;
    setYukleniyor(true);
    setHata(null);
    try {
      const sonuc = await panelServisi.dersOzetleriniGetir(ogretmen.id, veriKaynagi, token);
      setDersler(sonuc);
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Ders listesi alınamadı.');
    } finally {
      setYukleniyor(false);
    }
  }, [ogretmen, veriKaynagi, token]);

  useEffect(() => {
    void verileriYukle();
  }, [verileriYukle]);

  const oturumBaslat = async (ders: DersOzeti) => {
    if (!ogretmen) return;
    setHata(null);
    setIslemDersId(ders.id);
    try {
      const yeniOturum = await panelServisi.oturumBaslat(
        ders.id,
        ogretmen.id,
        veriKaynagi,
        token
      );
      navigate(`/oturumlar/${yeniOturum.id}/canli`);
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Oturum başlatılamadı.');
    } finally {
      setIslemDersId(null);
    }
  };

  const acikOturumuKapat = async (oturumId: number, dersId: number) => {
    const onay = window.confirm(
      'Açık yoklama oturumunu sonlandırmak istediğinize emin misiniz? İşaretlenmeyen öğrenciler devamsız sayılacaktır.'
    );
    if (!onay) return;

    setHata(null);
    setIslemDersId(dersId);
    try {
      await panelServisi.oturumBitir(oturumId, veriKaynagi, token);
      await verileriYukle();
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Oturum kapatılamadı.');
    } finally {
      setIslemDersId(null);
    }
  };

  const derseOgrenciEkle = async () => {
    if (!seciliDers) return;
    setOgrenciIslemde(true);
    setModalMesaj(null);
    try {
      const ogrenci = await panelServisi.derseOgrenciEkle(
        seciliDers.id,
        eklenecekNo,
        veriKaynagi,
        token
      );
      setDersOgrencileri(
        await panelServisi.dersOgrencileriniGetir(seciliDers.id, veriKaynagi, token)
      );
      setEklenecekNo('');
      setModalMesaj({
        tur: 'basari',
        metin: `${ogrenci.adSoyad} (${ogrenci.ogrenciNo}) derse eklendi.`,
      });
      void verileriYukle(); // karttaki öğrenci sayısı
    } catch (err: unknown) {
      setModalMesaj({
        tur: 'hata',
        metin: err instanceof Error ? err.message : 'Öğrenci derse eklenemedi.',
      });
    } finally {
      setOgrenciIslemde(false);
    }
  };

  const derstenCikar = async (ogrenci: Ogrenci) => {
    if (!seciliDers) return;
    const onay = window.confirm(
      `${ogrenci.adSoyad} (${ogrenci.ogrenciNo}) ${seciliDers.kod} dersinden çıkarılsın mı?\n` +
        'Eski yoklama kayıtları silinmez; öğrenci yeniden eklenirse tekrar görünür.'
    );
    if (!onay) return;

    setOgrenciIslemde(true);
    setModalMesaj(null);
    try {
      await panelServisi.derstenOgrenciCikar(seciliDers.id, ogrenci.id, veriKaynagi, token);
      setDersOgrencileri((liste) => liste.filter((o) => o.id !== ogrenci.id));
      setModalMesaj({ tur: 'basari', metin: `${ogrenci.adSoyad} dersten çıkarıldı.` });
      void verileriYukle();
    } catch (err: unknown) {
      setModalMesaj({
        tur: 'hata',
        metin: err instanceof Error ? err.message : 'Öğrenci dersten çıkarılamadı.',
      });
    } finally {
      setOgrenciIslemde(false);
    }
  };

  const ogrenciListesiniAc = async (ders: DersOzeti) => {
    setSeciliDers(ders);
    setEklenecekNo('');
    setModalMesaj(null);
    setOgrenciYukleniyor(true);
    try {
      const liste = await panelServisi.dersOgrencileriniGetir(ders.id, veriKaynagi, token);
      setDersOgrencileri(liste);
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Öğrenci listesi alınamadı.');
      setSeciliDers(null);
    } finally {
      setOgrenciYukleniyor(false);
    }
  };

  const aktifOturumluDers = dersler.find((d) => d.acikOturum !== null) ?? null;

  return (
    <div className="sayfa-kapsayici">
      <div className="sayfa-baslik-satiri">
        <div>
          <h1>Derslerim</h1>
          <p className="alt-aciklama">
            Yalnızca size tanımlı dersler listelenir. Yoklama almak için ilgili derste oturum
            başlatın.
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

      {aktifOturumluDers && aktifOturumluDers.acikOturum && (
        <div className="aktif-oturum-afisi" role="region" aria-label="Açık yoklama oturumu">
          <div className="afis-sol">
            <span className="canli-nokta" aria-hidden="true" />
            <div>
              <strong>
                Açık Yoklama Oturumu: {aktifOturumluDers.kod} — {aktifOturumluDers.ad}
              </strong>
              <span>
                Başlangıç: {saatDakikaBicimle(aktifOturumluDers.acikOturum.baslangic)} · Kamera
                uygulaması tanınan öğrencileri bu oturuma gönderir.
              </span>
            </div>
          </div>
          <div className="afis-sag">
            <Link
              to={`/oturumlar/${aktifOturumluDers.acikOturum.id}/canli`}
              className="buton buton-birincil"
            >
              Canlı Oturuma Git
            </Link>
            <button
              type="button"
              className="buton buton-tehlike"
              disabled={islemDersId === aktifOturumluDers.id}
              onClick={() =>
                void acikOturumuKapat(aktifOturumluDers.acikOturum!.id, aktifOturumluDers.id)
              }
            >
              Oturumu Bitir
            </button>
          </div>
        </div>
      )}

      {yukleniyor ? (
        <div className="bos-durum">Dersler yükleniyor...</div>
      ) : dersler.length === 0 ? (
        <div className="bos-durum">Hesabınıza tanımlı ders bulunamadı.</div>
      ) : (
        <div className="ders-izgarasi">
          {dersler.map((ders) => {
            const acikMi = Boolean(ders.acikOturum);
            const baskaAcikVarMi = Boolean(aktifOturumluDers && !acikMi);

            return (
              <article
                key={ders.id}
                className={`ders-karti ${acikMi ? 'ders-karti-canli' : ''}`}
              >
                <div className="ders-karti-ust">
                  <span className="ders-kod-rozeti">{ders.kod}</span>
                  {acikMi ? (
                    <span className="durum-rozeti durum-acik">Oturum Açık</span>
                  ) : (
                    <span className="durum-rozeti durum-kapali">Oturum Kapalı</span>
                  )}
                </div>

                <h2 className="ders-adi">{ders.ad}</h2>

                <dl className="ders-metrikleri">
                  <div>
                    <dt>Kayıtlı Öğrenci</dt>
                    <dd>{ders.ogrenciSayisi}</dd>
                  </div>
                  <div>
                    <dt>Tamamlanan Oturum</dt>
                    <dd>{ders.kapaliOturumSayisi}</dd>
                  </div>
                  <div>
                    <dt>Ortalama Katılım</dt>
                    <dd>{yuzdeBicimle(ders.ortalamaKatilimYuzdesi)}</dd>
                  </div>
                </dl>

                <div className="ders-aksiyonlari">
                  {acikMi && ders.acikOturum ? (
                    <Link
                      to={`/oturumlar/${ders.acikOturum.id}/canli`}
                      className="buton buton-birincil buton-tam"
                    >
                      Canlı Yoklama Ekranını Aç
                    </Link>
                  ) : (
                    <button
                      type="button"
                      className="buton buton-birincil buton-tam"
                      disabled={islemDersId === ders.id || baskaAcikVarMi}
                      title={
                        baskaAcikVarMi
                          ? 'Önce açık olan diğer yoklama oturumunu kapatmalısınız'
                          : 'Yeni yoklama oturumu başlatır'
                      }
                      onClick={() => void oturumBaslat(ders)}
                    >
                      {islemDersId === ders.id ? 'Başlatılıyor...' : 'Yoklama Oturumu Başlat'}
                    </button>
                  )}

                  <div className="ders-alt-butonlar">
                    <button
                      type="button"
                      className="buton buton-ikincil"
                      onClick={() => void ogrenciListesiniAc(ders)}
                    >
                      Öğrenci Listesi ({ders.ogrenciSayisi})
                    </button>
                    <Link
                      to={`/oturumlar?dersId=${ders.id}`}
                      className="buton buton-ikincil"
                    >
                      Geçmiş Oturumlar
                    </Link>
                  </div>
                </div>
              </article>
            );
          })}
        </div>
      )}

      {seciliDers && (
        <div
          className="modal-arkaplan"
          role="dialog"
          aria-modal="true"
          aria-labelledby="ogrenci-modal-baslik"
          onClick={() => setSeciliDers(null)}
        >
          <div className="modal-icerik" onClick={(e) => e.stopPropagation()}>
            <div className="modal-ust">
              <div>
                <h2 id="ogrenci-modal-baslik">
                  {seciliDers.kod} — {seciliDers.ad}
                </h2>
                <p className="alt-aciklama">
                  Derse kayıtlı öğrenciler ({dersOgrencileri.length} kişi)
                </p>
              </div>
              <button
                type="button"
                className="buton buton-ikincil buton-kucuk"
                onClick={() => setSeciliDers(null)}
              >
                Kapat
              </button>
            </div>

            <form
              className="derse-ekle-formu"
              onSubmit={(e) => {
                e.preventDefault();
                void derseOgrenciEkle();
              }}
            >
              <label className="form-etiket derse-ekle-etiket">
                Derse öğrenci ekle
                <input
                  className="form-girdi form-girdi-kucuk mono"
                  inputMode="numeric"
                  maxLength={10}
                  placeholder="10 haneli öğrenci no"
                  value={eklenecekNo}
                  onChange={(e) => setEklenecekNo(e.target.value.replace(/\D/g, ''))}
                  disabled={ogrenciIslemde}
                />
              </label>
              <button
                type="submit"
                className="buton buton-birincil buton-kucuk"
                disabled={ogrenciIslemde || eklenecekNo.length !== 10}
              >
                Derse Ekle
              </button>
            </form>
            <p className="alt-aciklama derse-ekle-not">
              Öğrenci önce kamera bilgisayarında kaydedilmiş olmalı (kayıt sunucuya otomatik gider).
            </p>

            {modalMesaj && (
              <div
                className={`uyari ${modalMesaj.tur === 'hata' ? 'uyari-hata' : 'uyari-basari'}`}
                role={modalMesaj.tur === 'hata' ? 'alert' : 'status'}
              >
                {modalMesaj.metin}
              </div>
            )}

            {ogrenciYukleniyor ? (
              <div className="bos-durum">Öğrenci listesi yükleniyor...</div>
            ) : (
              <div className="tablo-sarmalayici modal-tablo">
                <table className="veri-tablosu">
                  <thead>
                    <tr>
                      <th>Öğrenci No</th>
                      <th>Ad Soyad</th>
                      <th>KVKK Yüz Tanıma Rızası</th>
                      <th aria-label="İşlem" />
                    </tr>
                  </thead>
                  <tbody>
                    {dersOgrencileri.map((ogr) => (
                      <tr key={ogr.id}>
                        <td className="mono">{ogr.ogrenciNo}</td>
                        <td>{ogr.adSoyad}</td>
                        <td>
                          {ogr.rizaTarihi ? (
                            <span className="rozet rozet-yesil">
                              Onaylı ({kisaTarihBicimle(ogr.rizaTarihi)})
                            </span>
                          ) : (
                            <span className="rozet rozet-uyari">
                              Rıza Yok (Elle Yoklama)
                            </span>
                          )}
                        </td>
                        <td className="hucre-sag">
                          <button
                            type="button"
                            className="buton buton-ikincil buton-kucuk"
                            disabled={ogrenciIslemde}
                            onClick={() => void derstenCikar(ogr)}
                          >
                            Dersten Çıkar
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
