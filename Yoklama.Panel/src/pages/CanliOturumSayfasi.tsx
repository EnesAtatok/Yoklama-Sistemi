import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { apiBaseUrlGetir, panelServisi } from '../api/istemci';
import { oturumCanliYayininaAboneOl, type SignalRDurum } from '../api/signalr';
import type {
  OgrenciYoklamaSatiri,
  OturumDetayi,
  YoklamaAlindiOlayi,
} from '../api/swagger-types';
import { CanliSimulasyonCubugu } from '../components/CanliSimulasyonCubugu';
import { YoklamaTablosu } from '../components/YoklamaTablosu';
import { useAuth } from '../context/AuthContext';
import {
  gecenSureBicimle,
  saatDakikaBicimle,
  tamSaatBicimle,
  uzunTarihBicimle,
  yuzdeBicimle,
} from '../utils/tarih';

function metrikleriYenidenHesapla(
  onceki: OturumDetayi,
  guncelOgrenciler: OgrenciYoklamaSatiri[]
): OturumDetayi {
  const gelenler = guncelOgrenciler.filter((o) => o.geldi);
  const elleSayisi = gelenler.filter((o) => o.kaynak === 'elle').length;
  const kameraSayisi = gelenler.filter((o) => o.kaynak === 'kamera').length;
  const toplamOgrenci = guncelOgrenciler.length;
  const katilimYuzdesi =
    toplamOgrenci > 0 ? Math.round((gelenler.length / toplamOgrenci) * 1000) / 10 : 0;

  return {
    ...onceki,
    ogrenciler: guncelOgrenciler,
    toplamOgrenci,
    gelenSayisi: gelenler.length,
    elleSayisi,
    kameraSayisi,
    katilimYuzdesi,
  };
}

export function CanliOturumSayfasi() {
  const { id } = useParams<{ id: string }>();
  const oturumId = Number(id);
  const { ogretmen, token, veriKaynagi } = useAuth();
  const navigate = useNavigate();

  const [detay, setDetay] = useState<OturumDetayi | null>(null);
  const [yukleniyor, setYukleniyor] = useState(true);
  const [hata, setHata] = useState<string | null>(null);
  const [signalRDurum, setSignalRDurum] = useState<SignalRDurum>('baglaniyor');
  const [signalRHata, setSignalRHata] = useState<string | undefined>(undefined);
  const [simdiMs, setSimdiMs] = useState(() => Date.now());
  const [sonGelen, setSonGelen] = useState<OgrenciYoklamaSatiri | null>(null);
  const [vurgulananOgrenciId, setVurgulananOgrenciId] = useState<number | null>(null);
  const [islemdekiOgrenciId, setIslemdekiOgrenciId] = useState<number | null>(null);
  const [kapatiliyor, setKapatiliyor] = useState(false);

  const vurguZamanlayiciRef = useRef<number | null>(null);

  const oturumuYukle = useCallback(async () => {
    if (!ogretmen || Number.isNaN(oturumId)) return;
    setYukleniyor(true);
    setHata(null);
    try {
      const veri = await panelServisi.oturumDetayiGetir(
        oturumId,
        ogretmen.id,
        veriKaynagi,
        token
      );
      setDetay(veri);
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Oturum bilgileri alınamadı.');
    } finally {
      setYukleniyor(false);
    }
  }, [ogretmen, oturumId, veriKaynagi, token]);

  useEffect(() => {
    void oturumuYukle();
  }, [oturumuYukle]);

  // Canlı süre sayacı
  useEffect(() => {
    if (!detay || detay.oturum.durum !== 'acik') return;
    const t = window.setInterval(() => setSimdiMs(Date.now()), 1000);
    return () => window.clearInterval(t);
  }, [detay]);

  // SignalR /hub/yoklama canlı dinleme (yalnızca açık oturumda)
  useEffect(() => {
    if (!detay || detay.oturum.durum !== 'acik') return;

    const abonelik = oturumCanliYayininaAboneOl({
      oturumId: detay.oturum.id,
      veriKaynagi,
      token,
      apiBaseUrl: apiBaseUrlGetir(),
      onDurumDegisti: (yeniDurum, mesaj) => {
        setSignalRDurum(yeniDurum);
        setSignalRHata(mesaj);
      },
      onYoklamaAlindi: (olay: YoklamaAlindiOlayi) => {
        setDetay((mevcut) => {
          if (!mevcut) return mevcut;
          let bulunanSatir: OgrenciYoklamaSatiri | null = null;
          const yeniListe = mevcut.ogrenciler.map((satir) => {
            if (satir.ogrenciId !== olay.ogrenciId) return satir;
            const guncel: OgrenciYoklamaSatiri = {
              ...satir,
              geldi: true,
              zaman: olay.zaman,
              kaynak: olay.kaynak,
              mesafe: olay.mesafe,
            };
            bulunanSatir = guncel;
            return guncel;
          });

          if (bulunanSatir) {
            setSonGelen(bulunanSatir);
            setVurgulananOgrenciId(olay.ogrenciId);
            if (vurguZamanlayiciRef.current) {
              window.clearTimeout(vurguZamanlayiciRef.current);
            }
            vurguZamanlayiciRef.current = window.setTimeout(() => {
              setVurgulananOgrenciId(null);
            }, 4000);
          }

          return metrikleriYenidenHesapla(mevcut, yeniListe);
        });
      },
    });

    return () => {
      if (vurguZamanlayiciRef.current) {
        window.clearTimeout(vurguZamanlayiciRef.current);
      }
      void abonelik.kapat();
    };
  }, [detay?.oturum.id, detay?.oturum.durum, veriKaynagi, token]);

  const elleDuzelt = async (ogrenci: OgrenciYoklamaSatiri, yeniGeldiDurumu: boolean) => {
    if (!detay) return;
    setHata(null);
    setIslemdekiOgrenciId(ogrenci.ogrenciId);
    try {
      await panelServisi.elleYoklamaDuzelt(
        detay.oturum.id,
        ogrenci.ogrenciId,
        yeniGeldiDurumu,
        veriKaynagi,
        token
      );

      const simdiIso = new Date(Date.now() + 3 * 3600 * 1000)
        .toISOString()
        .replace('Z', '+03:00')
        .replace(/\.\d{3}/, '');

      setDetay((mevcut) => {
        if (!mevcut) return mevcut;
        const guncelOgrenciler = mevcut.ogrenciler.map((satir) => {
          if (satir.ogrenciId !== ogrenci.ogrenciId) return satir;
          return yeniGeldiDurumu
            ? {
                ...satir,
                geldi: true,
                zaman: simdiIso,
                kaynak: 'elle' as const,
                mesafe: null,
              }
            : {
                ...satir,
                geldi: false,
                zaman: null,
                kaynak: null,
                mesafe: null,
              };
        });
        return metrikleriYenidenHesapla(mevcut, guncelOgrenciler);
      });
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Elle düzeltme kaydedilemedi.');
    } finally {
      setIslemdekiOgrenciId(null);
    }
  };

  const oturumuBitir = async () => {
    if (!detay) return;
    const gelmeyenSayisi = detay.toplamOgrenci - detay.gelenSayisi;
    const onay = window.confirm(
      `Oturumu bitirmek üzeresiniz.\n\n` +
        `• Geldi: ${detay.gelenSayisi} öğrenci\n` +
        `• Gelmedi (Devamsız kalacak): ${gelmeyenSayisi} öğrenci\n\n` +
        `Onaylıyor musunuz?`
    );
    if (!onay) return;

    setKapatiliyor(true);
    setHata(null);
    try {
      await panelServisi.oturumBitir(detay.oturum.id, veriKaynagi, token);
      navigate(`/oturumlar/${detay.oturum.id}`, { replace: true });
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Oturum kapatılırken hata oluştu.');
      setKapatiliyor(false);
    }
  };

  if (yukleniyor) {
    return <div className="bos-durum">Canlı oturum yükleniyor...</div>;
  }

  if (!detay) {
    return (
      <div className="sayfa-kapsayici">
        {hata && <div className="uyari uyari-hata">{hata}</div>}
        <Link to="/dersler" className="buton buton-ikincil">
          Derslerime Dön
        </Link>
      </div>
    );
  }

  const acikMi = detay.oturum.durum === 'acik';
  const gelmeyenSayisi = detay.toplamOgrenci - detay.gelenSayisi;

  const baglantiEtiketi = () => {
    if (!acikMi) return <span className="durum-rozeti durum-kapali">Oturum Kapandı</span>;
    switch (signalRDurum) {
      case 'bagli':
        return <span className="durum-rozeti durum-acik">SignalR Canlı Bağlantı Aktif</span>;
      case 'simulasyon':
        return <span className="durum-rozeti durum-acik">Canlı Akış Hazır (Sahte Veri)</span>;
      case 'baglaniyor':
      case 'yeniden-baglaniyor':
        return <span className="rozet rozet-uyari">SignalR Bağlanıyor...</span>;
      default:
        return (
          <span className="rozet rozet-kirmizi" title={signalRHata}>
            Canlı Bağlantı Yok (Yenile ile takip edin)
          </span>
        );
    }
  };

  return (
    <div className="sayfa-kapsayici">
      <div className="ust-yol-cubugu">
        <Link to="/dersler" className="geri-link">
          ← Derslerime Dön
        </Link>
        {baglantiEtiketi()}
      </div>

      <div className="canli-baslik-karti">
        <div className="canli-baslik-sol">
          <div className="ders-ust-satir">
            <span className="ders-kod-rozeti">{detay.ders.kod}</span>
            <span className="oturum-no-etiketi">Oturum #{detay.oturum.id}</span>
          </div>
          <h1>{detay.ders.ad}</h1>
          <p className="alt-aciklama">
            {uzunTarihBicimle(detay.oturum.baslangic)} · Başlangıç:{' '}
            <strong>{saatDakikaBicimle(detay.oturum.baslangic)}</strong>
            {acikMi && (
              <>
                {' '}
                · Geçen Süre:{' '}
                <strong className="mono">
                  {gecenSureBicimle(detay.oturum.baslangic, simdiMs)}
                </strong>
              </>
            )}
          </p>
        </div>

        <div className="canli-baslik-sag">
          <button
            type="button"
            className="buton buton-ikincil"
            onClick={() => void oturumuYukle()}
          >
            Listeyi Yenile
          </button>
          {acikMi ? (
            <button
              type="button"
              className="buton buton-tehlike"
              disabled={kapatiliyor}
              onClick={() => void oturumuBitir()}
            >
              {kapatiliyor ? 'Kapatılıyor...' : 'Oturumu Bitir'}
            </button>
          ) : (
            <Link to={`/oturumlar/${detay.oturum.id}`} className="buton buton-birincil">
              Geçmiş Oturum Görünümü
            </Link>
          )}
        </div>
      </div>

      {hata && (
        <div className="uyari uyari-hata" role="alert">
          {hata}
        </div>
      )}

      {acikMi && veriKaynagi === 'mock' && (
        <CanliSimulasyonCubugu oturumId={detay.oturum.id} ogrenciler={detay.ogrenciler} />
      )}

      {sonGelen && (
        <div className="son-gelen-bildirimi" role="status" aria-live="polite">
          <span className="canli-nokta" aria-hidden="true" />
          <div>
            <strong>Son Tanınan Öğrenci:</strong> {sonGelen.ogrenciNo} — {sonGelen.adSoyad}
          </div>
          <span className="mono">{tamSaatBicimle(sonGelen.zaman)}</span>
          {sonGelen.mesafe !== null && (
            <span className="rozet rozet-mor">
              Mesafe: {sonGelen.mesafe.toLocaleString('tr-TR')}
            </span>
          )}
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
          <span className="ozet-etiket">Gelmedi</span>
          <strong className="ozet-deger">{gelmeyenSayisi}</strong>
          <span className="ozet-alt">Beklenen / Devamsız</span>
        </div>

        <div className="ozet-karti">
          <span className="ozet-etiket">Anlık Katılım</span>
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
        vurgulananOgrenciId={vurgulananOgrenciId}
        islemdekiOgrenciId={islemdekiOgrenciId}
        onElleDuzelt={(ogr, yeniDurum) => void elleDuzelt(ogr, yeniDurum)}
      />
    </div>
  );
}
