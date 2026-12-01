import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { raporServisi } from '../api/raporIstemci';
import type { OgrenciDevamDetayi, OgrenciOturumSatiri } from '../api/raporTipleri';
import { DevamsizlikRozeti } from '../components/DevamsizlikRozeti';
import { useAuth } from '../context/AuthContext';
import { DEVAMSIZLIK_SINIRI_YUZDE, devamsizlikDurumu } from '../utils/raporAyarlari';
import { saatDakikaBicimle, tamSaatBicimle, uzunTarihBicimle, yuzdeBicimle } from '../utils/tarih';
import './RaporlarSayfasi.css';

function pozitifTamSayi(deger: string | undefined): number | null {
  const sayi = Number(deger);
  return Number.isInteger(sayi) && sayi > 0 ? sayi : null;
}

function DurumRozeti({ durum }: { durum: OgrenciOturumSatiri['durum'] }) {
  if (durum === 'geldi') return <span className="rozet rozet-yesil">Geldi</span>;
  if (durum === 'gelmedi') return <span className="rozet rozet-kirmizi">Gelmedi</span>;
  return <span className="durum-rozeti durum-acik">Devam ediyor</span>;
}

function KaynakRozeti({ kaynak }: { kaynak: OgrenciOturumSatiri['kaynak'] }) {
  if (kaynak === 'kamera') return <span className="rozet rozet-mor">Kamera</span>;
  if (kaynak === 'elle') return <span className="rozet rozet-mavi">Elle</span>;
  return <span className="soluk-metin">—</span>;
}

export function OgrenciRaporSayfasi() {
  const { ogretmen, token, veriKaynagi } = useAuth();
  const params = useParams<{ dersId: string; ogrenciId: string }>();
  const dersId = pozitifTamSayi(params.dersId);
  const ogrenciId = pozitifTamSayi(params.ogrenciId);

  const [detay, setDetay] = useState<OgrenciDevamDetayi | null>(null);
  const [yukleniyor, setYukleniyor] = useState(true);
  const [hata, setHata] = useState<string | null>(null);

  // Başka bir öğrenciye geçilirse geç gelen eski yanıt yenisinin üstüne yazılmasın
  const sonIstekNo = useRef(0);

  const verileriYukle = useCallback(async () => {
    if (!ogretmen) return;
    const istekNo = ++sonIstekNo.current;
    if (dersId === null || ogrenciId === null) {
      setDetay(null);
      setHata('Adres geçersiz: ders ya da öğrenci okunamadı.');
      setYukleniyor(false);
      return;
    }
    setYukleniyor(true);
    setHata(null);
    try {
      const sonuc = await raporServisi.ogrenciDevamDetayiGetir(
        dersId,
        ogrenciId,
        ogretmen.id,
        veriKaynagi,
        token
      );
      if (istekNo === sonIstekNo.current) setDetay(sonuc);
    } catch (err: unknown) {
      if (istekNo === sonIstekNo.current) {
        setDetay(null);
        setHata(err instanceof Error ? err.message : 'Öğrenci devam detayı alınamadı.');
      }
    } finally {
      if (istekNo === sonIstekNo.current) setYukleniyor(false);
    }
  }, [ogretmen, dersId, ogrenciId, veriKaynagi, token]);

  useEffect(() => {
    void verileriYukle();
  }, [verileriYukle]);

  // Adres değiştiyse önceki öğrencinin verisi gösterilmez
  const gorunen =
    detay && detay.ders.id === dersId && detay.ogrenci.id === ogrenciId ? detay : null;

  const geriAdresi = dersId !== null ? `/raporlar?dersId=${dersId}` : '/raporlar';

  const icerik = () => {
    if (!gorunen) {
      return yukleniyor ? <div className="bos-durum">Devam bilgisi yükleniyor...</div> : null;
    }
    if (gorunen.oturumlar.length === 0) {
      return <div className="bos-durum">Bu ders için henüz oturum yok.</div>;
    }

    const durum = devamsizlikDurumu(gorunen, gorunen.toplamOturumSayisi);
    const durumKartSinifi =
      durum === 'asti' ? 'ozet-kirmizi' : durum === 'yakin' ? 'ozet-uyari' : 'ozet-yesil';
    const kapaliVarMi = gorunen.toplamOturumSayisi > 0;

    return (
      <>
        <div className="ozet-kartlari">
          <div className="ozet-karti">
            <span className="ozet-etiket">Katıldığı</span>
            <strong className="ozet-deger">
              {gorunen.katildigiOturumSayisi} / {gorunen.toplamOturumSayisi}
            </strong>
            <span className="ozet-alt">Kapalı oturum</span>
          </div>
          <div className="ozet-karti">
            <span className="ozet-etiket">Devamsızlık</span>
            <strong className="ozet-deger">{gorunen.devamsizlikSayisi}</strong>
            <span className="ozet-alt">Oturum</span>
          </div>
          <div className="ozet-karti ozet-yesil">
            <span className="ozet-etiket">Katılım</span>
            <strong className="ozet-deger">
              {yuzdeBicimle(kapaliVarMi ? gorunen.katilimYuzdesi : null)}
            </strong>
            <span className="ozet-alt">Kapalı oturumlara göre</span>
          </div>
          <div className={`ozet-karti ${durumKartSinifi}`}>
            <span className="ozet-etiket">Durum</span>
            <div className="ozet-deger">
              <DevamsizlikRozeti durum={durum} normalGoster />
            </div>
            <span className="ozet-alt">{`Sınır %${DEVAMSIZLIK_SINIRI_YUZDE} devamsızlık`}</span>
          </div>
        </div>

        <p className="alt-aciklama soluk-metin ince-metin">
          {`Yalnızca kapalı oturumlar sayılır; açık oturum bitirilince rapora girer. Devamsızlık sınırı %${DEVAMSIZLIK_SINIRI_YUZDE} (panel uyarısı).`}
        </p>

        <section className="kart">
          <div className="tablo-sarmalayici">
            <table className="veri-tablosu">
              <thead>
                <tr>
                  <th>Tarih</th>
                  <th>Saat</th>
                  <th>Durum</th>
                  <th>Geliş Saati</th>
                  <th>Kaynak</th>
                  <th>Not</th>
                </tr>
              </thead>
              <tbody>
                {gorunen.oturumlar.map((s) => {
                  const sayilmaz = s.durum === 'devam-ediyor';
                  const notlar = [
                    sayilmaz ? 'Sayılmaz: oturum devam ediyor' : null,
                    s.duzeltmeNotu,
                  ].filter((n): n is string => n !== null);
                  return (
                    <tr key={s.oturumId} className={sayilmaz ? 'satir-sayilmaz' : undefined}>
                      <td>{uzunTarihBicimle(s.baslangic)}</td>
                      <td className="mono">
                        {saatDakikaBicimle(s.baslangic)} –{' '}
                        {s.bitis ? saatDakikaBicimle(s.bitis) : 'Devam ediyor'}
                      </td>
                      <td>
                        <DurumRozeti durum={s.durum} />
                      </td>
                      <td className="mono">{s.gelisZamani ? tamSaatBicimle(s.gelisZamani) : '—'}</td>
                      <td>
                        <KaynakRozeti kaynak={s.kaynak} />
                      </td>
                      <td className="soluk-metin ince-metin">{notlar.join(' · ')}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </section>
      </>
    );
  };

  return (
    <div className="sayfa-kapsayici">
      <div className="ust-yol-cubugu">
        <Link to={geriAdresi} className="geri-link">
          ← Ders raporuna dön
        </Link>
      </div>

      <div className="sayfa-baslik-satiri">
        <div>
          <h1>{gorunen ? gorunen.ogrenci.adSoyad : 'Öğrenci Devam Detayı'}</h1>
          {gorunen && (
            <div className="alt-aciklama ogrenci-rapor-alt">
              <span className="mono">{gorunen.ogrenci.ogrenciNo}</span>
              <span className="ders-kod-rozeti">{gorunen.ders.kod}</span>
              <span>{gorunen.ders.ad}</span>
            </div>
          )}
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

      {icerik()}
    </div>
  );
}
