import { useCallback, useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { panelServisi } from '../api/istemci';
import type { OgrenciYoklamaSatiri, OturumDetayi } from '../api/swagger-types';
import { YoklamaTablosu } from '../components/YoklamaTablosu';
import { useAuth } from '../context/AuthContext';
import { saatDakikaBicimle, uzunTarihBicimle, yuzdeBicimle } from '../utils/tarih';

export function OturumDetaySayfasi() {
  const { id } = useParams<{ id: string }>();
  const oturumId = Number(id);
  const { ogretmen, token, veriKaynagi } = useAuth();

  const [detay, setDetay] = useState<OturumDetayi | null>(null);
  const [yukleniyor, setYukleniyor] = useState(true);
  const [hata, setHata] = useState<string | null>(null);
  const [bilgi, setBilgi] = useState<string | null>(null);
  const [islemdekiOgrenciId, setIslemdekiOgrenciId] = useState<number | null>(null);

  const detayiYukle = useCallback(async () => {
    if (!ogretmen || Number.isNaN(oturumId)) return;
    setYukleniyor(true);
    setHata(null);
    try {
      const sonuc = await panelServisi.oturumDetayiGetir(
        oturumId,
        ogretmen.id,
        veriKaynagi,
        token
      );
      setDetay(sonuc);
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Oturum detayı alınamadı.');
    } finally {
      setYukleniyor(false);
    }
  }, [ogretmen, oturumId, veriKaynagi, token]);

  useEffect(() => {
    void detayiYukle();
  }, [detayiYukle]);

  const elleDuzelt = async (ogrenci: OgrenciYoklamaSatiri, yeniGeldiDurumu: boolean) => {
    if (!detay) return;
    setHata(null);
    setBilgi(null);
    setIslemdekiOgrenciId(ogrenci.ogrenciId);
    try {
      await panelServisi.elleYoklamaDuzelt(
        detay.oturum.id,
        ogrenci.ogrenciId,
        yeniGeldiDurumu,
        veriKaynagi,
        token
      );
      await detayiYukle();
      setBilgi(
        `${ogrenci.ogrenciNo} — ${ogrenci.adSoyad} için yoklama durumu "${
          yeniGeldiDurumu ? 'Geldi (Elle)' : 'Gelmedi'
        }" olarak güncellendi.`
      );
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Yoklama düzeltmesi yapılamadı.');
    } finally {
      setIslemdekiOgrenciId(null);
    }
  };

  if (yukleniyor) {
    return <div className="bos-durum">Oturum detayı yükleniyor...</div>;
  }

  if (!detay) {
    return (
      <div className="sayfa-kapsayici">
        {hata && <div className="uyari uyari-hata">{hata}</div>}
        <Link to="/oturumlar" className="buton buton-ikincil">
          Oturum Listesine Dön
        </Link>
      </div>
    );
  }

  const acikMi = detay.oturum.durum === 'acik';
  const gelmeyenSayisi = detay.toplamOgrenci - detay.gelenSayisi;

  return (
    <div className="sayfa-kapsayici">
      <div className="ust-yol-cubugu">
        <Link to={`/oturumlar?dersId=${detay.ders.id}`} className="geri-link">
          ← {detay.ders.kod} Oturumlarına Dön
        </Link>
        {acikMi ? (
          <span className="durum-rozeti durum-acik">Oturum Hâlâ Açık</span>
        ) : (
          <span className="durum-rozeti durum-kapali">Tamamlanmış Oturum</span>
        )}
      </div>

      <div className="canli-baslik-karti">
        <div className="canli-baslik-sol">
          <div className="ders-ust-satir">
            <span className="ders-kod-rozeti">{detay.ders.kod}</span>
            <span className="oturum-no-etiketi">Oturum #{detay.oturum.id}</span>
          </div>
          <h1>{detay.ders.ad}</h1>
          <p className="alt-aciklama">
            {uzunTarihBicimle(detay.oturum.baslangic)} · Saat:{' '}
            <strong>
              {saatDakikaBicimle(detay.oturum.baslangic)} –{' '}
              {detay.oturum.bitis ? saatDakikaBicimle(detay.oturum.bitis) : 'Devam ediyor'}
            </strong>
          </p>
        </div>

        <div className="canli-baslik-sag">
          {acikMi && (
            <Link to={`/oturumlar/${detay.oturum.id}/canli`} className="buton buton-birincil">
              Canlı Yoklama Ekranına Geç
            </Link>
          )}
          <button
            type="button"
            className="buton buton-ikincil"
            onClick={() => void detayiYukle()}
          >
            Yenile
          </button>
        </div>
      </div>

      {hata && (
        <div className="uyari uyari-hata" role="alert">
          {hata}
        </div>
      )}

      {bilgi && (
        <div className="uyari uyari-basari" role="status">
          {bilgi}
        </div>
      )}

      <div className="ozet-kartlari">
        <div className="ozet-karti">
          <span className="ozet-etiket">Derse Kayıtlı</span>
          <strong className="ozet-deger">{detay.toplamOgrenci}</strong>
          <span className="ozet-alt">Toplam öğrenci</span>
        </div>

        <div className="ozet-karti ozet-yesil">
          <span className="ozet-etiket">Geldi</span>
          <strong className="ozet-deger">{detay.gelenSayisi}</strong>
          <span className="ozet-alt">
            Kamera: {detay.kameraSayisi} · Elle: {detay.elleSayisi}
          </span>
        </div>

        <div className="ozet-karti ozet-kirmizi">
          <span className="ozet-etiket">Devamsız (Gelmedi)</span>
          <strong className="ozet-deger">{gelmeyenSayisi}</strong>
          <span className="ozet-alt">Yoklama kaydı yok</span>
        </div>

        <div className="ozet-karti">
          <span className="ozet-etiket">Oturum Katılımı</span>
          <strong className="ozet-deger">{yuzdeBicimle(detay.katilimYuzdesi)}</strong>
          <div className="ilerleme-cubugu" aria-hidden="true">
            <div
              className="ilerleme-dolgu"
              style={{ width: `${Math.min(100, detay.katilimYuzdesi)}%` }}
            />
          </div>
        </div>
      </div>

      <YoklamaTablosu
        ogrenciler={detay.ogrenciler}
        oturumBaslangic={detay.oturum.baslangic}
        islemdekiOgrenciId={islemdekiOgrenciId}
        onElleDuzelt={(ogr, yeniDurum) => void elleDuzelt(ogr, yeniDurum)}
      />
    </div>
  );
}
