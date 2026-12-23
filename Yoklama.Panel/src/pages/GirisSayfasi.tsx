import React, { useMemo, useState } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import {
  SAHTE_VERI_KULLANILABILIR,
  mockOrnekOgretmenleriGetir,
  mockVeritabaniniSifirla,
  varsayilanVeriKaynagiGetir,
  type VeriKaynagiModu,
} from '../api/istemci';
import { useAuth } from '../context/AuthContext';

export function GirisSayfasi() {
  const { girisYapildiMi, girisYap, rol, oturumSuresiDoldu } = useAuth();
  const navigate = useNavigate();

  const [veriKaynagi, setVeriKaynagi] = useState<VeriKaynagiModu>(() =>
    varsayilanVeriKaynagiGetir()
  );
  const [eposta, setEposta] = useState(veriKaynagi === 'mock' ? 'selin.karaca@ornek.edu.tr' : '');
  const [sifre, setSifre] = useState(veriKaynagi === 'mock' ? '123456' : '');
  const [yukleniyor, setYukleniyor] = useState(false);
  const [hata, setHata] = useState<string | null>(null);
  const [bilgiMesaji, setBilgiMesaji] = useState<string | null>(null);

  const ornekOgretmenler = useMemo(
    () => (SAHTE_VERI_KULLANILABILIR ? mockOrnekOgretmenleriGetir() : []),
    []
  );

  if (girisYapildiMi) {
    return <Navigate to={rol === 'mudur' ? '/mudur' : '/dersler'} replace />;
  }

  const gonder = async (e: React.FormEvent) => {
    e.preventDefault();
    setHata(null);
    setBilgiMesaji(null);
    setYukleniyor(true);
    try {
      await girisYap(eposta, sifre, veriKaynagi);
      navigate('/', { replace: true }); // App, role göre /dersler ya da /mudur'a yönlendirir
    } catch (err: unknown) {
      setHata(err instanceof Error ? err.message : 'Giriş yapılırken bir hata oluştu.');
    } finally {
      setYukleniyor(false);
    }
  };

  const hizliHesapSec = (secilenEposta: string) => {
    setEposta(secilenEposta);
    setSifre('123456');
    setHata(null);
    setBilgiMesaji(null);
  };

  const testVerisiniSifirla = () => {
    mockVeritabaniniSifirla();
    setBilgiMesaji('Sahte veritabanı docs/test-verisi/ornek-veri.json başlangıç durumuna sıfırlandı.');
    setHata(null);
  };

  return (
    <div className="giris-kapsayici">
      <div className="giris-karti">
        <div className="giris-baslik-alani">
          <div className="marka-ikon marka-ikon-buyuk" aria-hidden="true">
            YS
          </div>
          <h1>Öğretmen Paneli Girişi</h1>
          <p>Ders oturumlarını başlatın, canlı yoklamayı izleyin ve kayıtları yönetin.</p>
        </div>

        {SAHTE_VERI_KULLANILABILIR && (
          <div className="mod-secici" role="radiogroup" aria-label="Çalışma modu seçimi">
            <button
              type="button"
              className={`mod-secenek ${veriKaynagi === 'mock' ? 'aktif' : ''}`}
              onClick={() => {
                setVeriKaynagi('mock');
                setHata(null);
              }}
            >
              <strong>Sahte Veri Modu</strong>
              <span>ornek-veri.json ile çevrimdışı çalışır</span>
            </button>
            <button
              type="button"
              className={`mod-secenek ${veriKaynagi === 'api' ? 'aktif' : ''}`}
              onClick={() => {
                setVeriKaynagi('api');
                setHata(null);
              }}
            >
              <strong>Gerçek Sunucu (API)</strong>
              <span>POST /api/auth/giris + SignalR</span>
            </button>
          </div>
        )}

        {oturumSuresiDoldu && !hata && (
          <div className="uyari uyari-hata" role="alert">
            Oturumunuzun süresi doldu. Lütfen yeniden giriş yapın.
          </div>
        )}

        {hata && (
          <div className="uyari uyari-hata" role="alert">
            {hata}
          </div>
        )}

        {bilgiMesaji && (
          <div className="uyari uyari-basari" role="status">
            {bilgiMesaji}
          </div>
        )}

        <form onSubmit={gonder} className="giris-formu">
          <label className="form-etiket">
            Kurumsal E-posta
            <input
              // type="email" değil: tarayıcı "müdür@..." gibi Türkçe harfli adresleri geçersiz sayıp formu göndermiyor
              type="text"
              inputMode="email"
              autoCapitalize="none"
              spellCheck={false}
              className="form-girdi"
              value={eposta}
              onChange={(e) => setEposta(e.target.value)}
              placeholder="ornek@ornek.edu.tr"
              autoComplete="username"
              required
            />
          </label>

          <label className="form-etiket">
            Şifre
            <input
              type="password"
              className="form-girdi"
              value={sifre}
              onChange={(e) => setSifre(e.target.value)}
              placeholder="••••••••"
              autoComplete="current-password"
              required
            />
          </label>

          <button type="submit" className="buton buton-birincil buton-tam" disabled={yukleniyor}>
            {yukleniyor ? 'Giriş yapılıyor...' : 'Panele Giriş Yap'}
          </button>
        </form>

        {veriKaynagi === 'mock' && (
          <div className="hizli-hesaplar">
            <div className="hizli-hesaplar-ust">
              <span>Örnek Öğretmen Hesapları (ornek-veri.json)</span>
              <button
                type="button"
                className="metin-buton"
                onClick={testVerisiniSifirla}
                title="Yerel değişiklikleri temizleyip ornek-veri.json verisine döner"
              >
                Veriyi Sıfırla
              </button>
            </div>
            <div className="hesap-kartlari">
              {ornekOgretmenler.map((ogr) => (
                <button
                  key={ogr.id}
                  type="button"
                  className={`hesap-cip ${eposta === ogr.eposta ? 'secili' : ''}`}
                  onClick={() => hizliHesapSec(ogr.eposta)}
                >
                  <strong>{ogr.adSoyad}</strong>
                  <span>{ogr.eposta}</span>
                </button>
              ))}
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
