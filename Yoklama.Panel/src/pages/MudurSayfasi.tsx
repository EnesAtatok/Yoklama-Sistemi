import React, { useCallback, useEffect, useState } from 'react';
import { mudurServisi } from '../api/mudurIstemci';
import type { MudurDersi, MudurOgretmeni } from '../api/swagger-types';
import { useAuth } from '../context/AuthContext';

function hataMetni(err: unknown, varsayilan: string): string {
  return err instanceof Error ? err.message : varsayilan;
}

/** Müdür paneli: derslere öğretmen atama ve yeni ders oluşturma (masaüstündeki MudurPenceresi'nin karşılığı). */
export function MudurSayfasi() {
  const { token } = useAuth();
  const [ogretmenler, setOgretmenler] = useState<MudurOgretmeni[]>([]);
  const [dersler, setDersler] = useState<MudurDersi[]>([]);
  const [yukleniyor, setYukleniyor] = useState(true);
  const [islemde, setIslemde] = useState(false);
  const [hata, setHata] = useState<string | null>(null);
  const [bilgi, setBilgi] = useState<string | null>(null);
  const [yeniKod, setYeniKod] = useState('');
  const [yeniAd, setYeniAd] = useState('');
  const [yeniOgretmenId, setYeniOgretmenId] = useState('');

  const yukle = useCallback(async () => {
    const [o, d] = await Promise.all([
      mudurServisi.ogretmenleriGetir(token),
      mudurServisi.dersleriGetir(token),
    ]);
    setOgretmenler(o);
    setDersler(d);
  }, [token]);

  const yenile = useCallback(async () => {
    setHata(null);
    setYukleniyor(true);
    try {
      await yukle();
    } catch (err: unknown) {
      setHata(hataMetni(err, 'Dersler alınamadı.'));
    } finally {
      setYukleniyor(false);
    }
  }, [yukle]);

  useEffect(() => {
    void yenile();
  }, [yenile]);

  const ata = async (ders: MudurDersi, ogretmenId: number) => {
    const yeni = ogretmenler.find((o) => o.id === ogretmenId);
    if (!yeni || ogretmenId === ders.ogretmenId) return;
    const onay = window.confirm(
      `${ders.kod} · ${ders.ad} dersi ${yeni.adSoyad} öğretmenine atansın mı?\n\n` +
        `${ders.ogretmenAdSoyad} bu dersi, oturumlarını ve raporlarını artık göremez.`
    );
    if (!onay) return;

    setIslemde(true);
    setHata(null);
    setBilgi(null);
    try {
      await mudurServisi.dersAta(ders.id, ogretmenId, token);
      setBilgi(`${ders.kod} artık ${yeni.adSoyad} öğretmeninde.`);
    } catch (err: unknown) {
      setHata(hataMetni(err, 'Ders atanamadı.'));
    }
    // Hata olsa da yenilenir: ör. bu arada oturum açılmış olabilir
    await yukle().catch(() => undefined);
    setIslemde(false);
  };

  const olustur = async (e: React.FormEvent) => {
    e.preventDefault();
    setIslemde(true);
    setHata(null);
    setBilgi(null);
    try {
      const ders = await mudurServisi.dersOlustur(
        yeniKod.trim(),
        yeniAd.trim(),
        Number(yeniOgretmenId),
        token
      );
      setYeniKod('');
      setYeniAd('');
      setBilgi(`${ders.kod} · ${ders.ad} oluşturuldu ve ${ders.ogretmenAdSoyad} öğretmenine verildi.`);
      await yukle().catch(() => undefined);
    } catch (err: unknown) {
      setHata(hataMetni(err, 'Ders oluşturulamadı.'));
    } finally {
      setIslemde(false);
    }
  };

  return (
    <div className="sayfa-kapsayici">
      <div className="sayfa-baslik-satiri">
        <div>
          <h1>Ders Atama</h1>
          <p className="alt-aciklama">
            Her dersin tek öğretmeni vardır. Açık oturumu olan ders, oturum bitene kadar başka öğretmene
            atanamaz.
          </p>
        </div>
        <button
          type="button"
          className="buton buton-ikincil"
          onClick={() => void yenile()}
          disabled={yukleniyor || islemde}
        >
          Yenile
        </button>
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

      <section className="kart">
        <div className="tablo-sarmalayici">
          <table className="veri-tablosu">
            <thead>
              <tr>
                <th>Ders</th>
                <th>Öğrenci</th>
                <th>Durum</th>
                <th>Öğretmen</th>
              </tr>
            </thead>
            <tbody>
              {dersler.length === 0 && (
                <tr>
                  <td colSpan={4} className="tablo-bos-hucre">
                    {yukleniyor ? 'Dersler yükleniyor...' : 'Henüz ders yok.'}
                  </td>
                </tr>
              )}
              {dersler.map((ders) => (
                <tr key={ders.id}>
                  <td>
                    <span className="ders-kod-rozeti">{ders.kod}</span> {ders.ad}
                  </td>
                  <td>{ders.ogrenciSayisi}</td>
                  <td>
                    {ders.acikOturumVar ? (
                      <span className="durum-rozeti durum-acik">Oturum Açık</span>
                    ) : (
                      <span className="durum-rozeti durum-kapali">Oturum Kapalı</span>
                    )}
                  </td>
                  <td>
                    <select
                      className="form-girdi"
                      aria-label={`${ders.kod} dersinin öğretmeni`}
                      value={ders.ogretmenId}
                      disabled={ders.acikOturumVar || islemde}
                      onChange={(e) => void ata(ders, Number(e.target.value))}
                    >
                      {ogretmenler.map((o) => (
                        <option key={o.id} value={o.id}>
                          {o.adSoyad}
                        </option>
                      ))}
                    </select>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      <section className="kart" style={{ padding: '1.25rem' }}>
        <h2 style={{ marginTop: 0 }}>Yeni Ders</h2>
        <form className="giris-formu" onSubmit={(e) => void olustur(e)}>
          <label className="form-etiket">
            Ders kodu
            <input
              className="form-girdi"
              value={yeniKod}
              onChange={(e) => setYeniKod(e.target.value)}
              placeholder="ör. BLM401"
              maxLength={20}
              required
            />
          </label>
          <label className="form-etiket">
            Ders adı
            <input
              className="form-girdi"
              value={yeniAd}
              onChange={(e) => setYeniAd(e.target.value)}
              placeholder="ör. Bilgisayar Grafikleri"
              maxLength={200}
              required
            />
          </label>
          <label className="form-etiket">
            Öğretmen
            <select
              className="form-girdi"
              value={yeniOgretmenId}
              onChange={(e) => setYeniOgretmenId(e.target.value)}
              required
            >
              <option value="">Öğretmen seçin</option>
              {ogretmenler.map((o) => (
                <option key={o.id} value={o.id}>
                  {o.adSoyad}
                </option>
              ))}
            </select>
          </label>
          <button type="submit" className="buton buton-birincil" disabled={islemde}>
            Dersi Oluştur
          </button>
        </form>
      </section>
    </div>
  );
}
