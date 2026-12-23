import hamOrnekVeri from '../../../docs/test-verisi/ornek-veri.json';
import {
  dersEsle,
  girisYanitiEsle,
  kaynakNormallestir,
  ogrenciEsle,
  oturumEsle,
  simdiTrIso,
  yoklamaKaydiEsle,
} from './mappers';
import { yerelYoklamaOlayiYayinla } from './signalr';
import type {
  Ders,
  DersOzeti,
  GirisIstegi,
  GirisYaniti,
  KullaniciRolu,
  Ogrenci,
  OgrenciYoklamaSatiri,
  Ogretmen,
  Oturum,
  OturumDetayi,
  YoklamaKaydi,
} from './swagger-types';

export type VeriKaynagiModu = 'mock' | 'api';

const MOCK_DB_KEY = 'yoklama_panel_mock_db_v1';
const OTURUM_SAKLAMA_KEY = 'yoklama_panel_auth_v1';

interface MockVeritabani {
  ogretmenler: Array<Ogretmen & { sifreHash: string }>;
  dersler: Ders[];
  ogrenciler: Ogrenci[];
  dersOgrencileri: Array<{ dersId: number; ogrenciId: number }>;
  oturumlar: Oturum[];
  yoklamalar: YoklamaKaydi[];
}

export interface KayitliOturumBilgisi {
  token: string;
  ogretmen: Ogretmen;
  veriKaynagi: VeriKaynagiModu;
  /** Eski kayıtlarda yoktur; öğretmen sayılır. */
  rol?: KullaniciRolu;
}

/**
 * Sahte veri modu yalnızca geliştirme sunucusunda (npm run dev) vardır. Yayın derlemesinde .env ne derse desin
 * kapalıdır: şifre denetlemez ve öğretmen fark etmeden sahte veriyle çalışabilirdi.
 */
export const SAHTE_VERI_KULLANILABILIR: boolean = import.meta.env.DEV;

export function varsayilanVeriKaynagiGetir(): VeriKaynagiModu {
  if (!SAHTE_VERI_KULLANILABILIR) return 'api';
  return import.meta.env.VITE_VERI_KAYNAGI === 'api' ? 'api' : 'mock';
}

export function apiBaseUrlGetir(): string {
  return (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/+$/, '');
}

export function kayitliAuthGetir(): KayitliOturumBilgisi | null {
  try {
    const ham = localStorage.getItem(OTURUM_SAKLAMA_KEY);
    if (!ham) return null;
    const veri = JSON.parse(ham) as KayitliOturumBilgisi;
    if (!veri?.ogretmen?.id || !veri?.token) return null;
    // Eski bir derlemeden kalmış sahte oturum yayında geçerli sayılmaz
    if (veri.veriKaynagi !== 'api' && !SAHTE_VERI_KULLANILABILIR) return null;
    return veri;
  } catch {
    return null;
  }
}

export function kayitliAuthKaydet(bilgi: KayitliOturumBilgisi | null): void {
  if (!bilgi) {
    localStorage.removeItem(OTURUM_SAKLAMA_KEY);
    return;
  }
  localStorage.setItem(OTURUM_SAKLAMA_KEY, JSON.stringify(bilgi));
}

function baslangicMockDbOlustur(): MockVeritabani {
  return {
    ogretmenler: hamOrnekVeri.Ogretmen.map((o) => ({
      id: o.Id,
      adSoyad: o.AdSoyad,
      eposta: o.Eposta,
      sifreHash: o.SifreHash,
    })),
    dersler: hamOrnekVeri.Ders.map((d) => ({
      id: d.Id,
      kod: d.Kod,
      ad: d.Ad,
      ogretmenId: d.OgretmenId,
    })),
    ogrenciler: hamOrnekVeri.Ogrenci.map((ogr) => ({
      id: ogr.Id,
      ogrenciNo: ogr.OgrenciNo,
      adSoyad: ogr.AdSoyad,
      rizaTarihi: ogr.RizaTarihi,
    })),
    dersOgrencileri: hamOrnekVeri.DersOgrenci.map((doKayit) => ({
      dersId: doKayit.DersId,
      ogrenciId: doKayit.OgrenciId,
    })),
    oturumlar: hamOrnekVeri.Oturum.map((ot) => ({
      id: ot.Id,
      dersId: ot.DersId,
      baslangic: ot.Baslangic,
      bitis: ot.Bitis,
      durum: ot.Durum === 'acik' ? 'acik' : 'kapali',
    })),
    yoklamalar: hamOrnekVeri.Yoklama.map((yk) => ({
      id: yk.Id,
      oturumId: yk.OturumId,
      ogrenciId: yk.OgrenciId,
      zaman: yk.Zaman,
      kaynak: yk.Kaynak === 'elle' ? 'elle' : 'kamera',
      mesafe: yk.Mesafe,
    })),
  };
}

export function mockDbOku(): MockVeritabani {
  try {
    const saklanan = localStorage.getItem(MOCK_DB_KEY);
    if (saklanan) {
      const cozulmus = JSON.parse(saklanan) as MockVeritabani;
      if (Array.isArray(cozulmus.dersler) && Array.isArray(cozulmus.oturumlar)) {
        return cozulmus;
      }
    }
  } catch {
    // Bozuk veri varsa varsayılana dönülür
  }
  const taze = baslangicMockDbOlustur();
  localStorage.setItem(MOCK_DB_KEY, JSON.stringify(taze));
  return taze;
}

function mockDbYaz(db: MockVeritabani): void {
  localStorage.setItem(MOCK_DB_KEY, JSON.stringify(db));
}

export function mockVeritabaniniSifirla(): void {
  const taze = baslangicMockDbOlustur();
  mockDbYaz(taze);
}

export function mockOrnekOgretmenleriGetir(): Ogretmen[] {
  const db = mockDbOku();
  return db.ogretmenler.map(({ id, adSoyad, eposta }) => ({ id, adSoyad, eposta }));
}

type OturumBittiDinleyici = (token: string) => void;
let oturumBittiDinleyici: OturumBittiDinleyici | null = null;

/** Sunucu bir token'ı kabul etmediğinde (401) çağrılacak işlev; AuthContext giriş sayfasına döndürür. */
export function oturumBittiDinle(dinleyici: OturumBittiDinleyici): () => void {
  oturumBittiDinleyici = dinleyici;
  return () => {
    if (oturumBittiDinleyici === dinleyici) oturumBittiDinleyici = null;
  };
}

/**
 * İsteği gönderir; başarılıysa ham yanıtı döner, değilse sunucunun hata mesajıyla Error fırlatır.
 * Gövdeyi okumaz: JSON için apiIstek, dosya (Excel) indirme için K4'ün raporIstemci.ts'si kullanır.
 */
export async function apiYanitAl(
  yol: string,
  token: string | null,
  ayarlar: RequestInit = {}
): Promise<Response> {
  const url = `${apiBaseUrlGetir()}${yol}`;
  const basliklar = new Headers(ayarlar.headers);
  if (!basliklar.has('Content-Type') && ayarlar.body) {
    basliklar.set('Content-Type', 'application/json');
  }
  if (token) {
    basliklar.set('Authorization', `Bearer ${token}`);
  }

  let yanit: Response;
  try {
    yanit = await fetch(url, { ...ayarlar, headers: basliklar });
  } catch {
    throw new Error(
      SAHTE_VERI_KULLANILABILIR
        ? 'Sunucuya ulaşılamadı. K2 API sunucusunun çalıştığından emin olun veya Sahte Veri modunu kullanın.'
        : 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.'
    );
  }

  if (yanit.status === 401 && token) {
    oturumBittiDinleyici?.(token);
    throw new Error('Oturumunuzun süresi doldu. Lütfen yeniden giriş yapın.');
  }

  if (!yanit.ok) {
    let hataMesaji = `Sunucu hatası (${yanit.status})`;
    try {
      const icerik = await yanit.text();
      if (icerik) {
        try {
          const json = JSON.parse(icerik) as Record<string, unknown>;
          hataMesaji = String(
            json.mesaj ?? json.message ?? json.title ?? json.error ?? hataMesaji
          );
        } catch {
          hataMesaji = icerik;
        }
      }
    } catch {
      // Varsayılan hata mesajı korunur
    }
    throw new Error(hataMesaji);
  }

  return yanit;
}

export async function apiIstek<T>(
  yol: string,
  token: string | null,
  ayarlar: RequestInit = {}
): Promise<T> {
  const yanit = await apiYanitAl(yol, token, ayarlar);

  if (yanit.status === 204) {
    return undefined as T;
  }

  const metin = await yanit.text();
  if (!metin) {
    return undefined as T;
  }
  return JSON.parse(metin) as T;
}

function oturumDetayiOlustur(
  oturum: Oturum,
  ders: Ders,
  dersinOgrencileri: Ogrenci[],
  oturumYoklamalari: YoklamaKaydi[]
): OturumDetayi {
  const yoklamaMap = new Map<number, YoklamaKaydi>();
  for (const yk of oturumYoklamalari) {
    yoklamaMap.set(yk.ogrenciId, yk);
  }

  const ogrenciler: OgrenciYoklamaSatiri[] = dersinOgrencileri
    .slice()
    .sort((a, b) => a.ogrenciNo.localeCompare(b.ogrenciNo, 'tr-TR'))
    .map((ogr) => {
      const kayit = yoklamaMap.get(ogr.id);
      return {
        ogrenciId: ogr.id,
        ogrenciNo: ogr.ogrenciNo,
        adSoyad: ogr.adSoyad,
        rizaTarihi: ogr.rizaTarihi,
        geldi: Boolean(kayit),
        zaman: kayit?.zaman ?? null,
        kaynak: kayit?.kaynak ?? null,
        mesafe: kayit ? kayit.mesafe : null,
      };
    });

  const gelenler = ogrenciler.filter((o) => o.geldi);
  const elleSayisi = gelenler.filter((o) => o.kaynak === 'elle').length;
  const kameraSayisi = gelenler.filter((o) => o.kaynak === 'kamera').length;
  const toplamOgrenci = ogrenciler.length;
  const katilimYuzdesi =
    toplamOgrenci > 0 ? Math.round((gelenler.length / toplamOgrenci) * 1000) / 10 : 0;

  return {
    oturum,
    ders,
    ogrenciler,
    toplamOgrenci,
    gelenSayisi: gelenler.length,
    elleSayisi,
    kameraSayisi,
    katilimYuzdesi,
  };
}

/**
 * Panelin tüm veri işlemlerini yürüten birleşik servis.
 * `veriKaynagi === 'mock'` iken K4'ün `docs/test-verisi/ornek-veri.json` verisiyle çalışır;
 * `veriKaynagi === 'api'` iken K2'nin REST API uçlarını çağırır.
 */
export const panelServisi = {
  async girisYap(istek: GirisIstegi, mod: VeriKaynagiModu): Promise<GirisYaniti> {
    const temizEposta = istek.eposta.trim().toLocaleLowerCase('tr-TR');
    if (!temizEposta || !istek.sifre.trim()) {
      throw new Error('Lütfen e-posta ve şifre alanlarını doldurun.');
    }

    if (mod === 'mock') {
      const db = mockDbOku();
      const bulunan = db.ogretmenler.find(
        (o) => o.eposta.toLocaleLowerCase('tr-TR') === temizEposta
      );
      if (!bulunan) {
        throw new Error(
          'Bu e-posta ile kayıtlı öğretmen bulunamadı. Örnek hesaplar: selin.karaca@ornek.edu.tr veya kemal.turkmen@ornek.edu.tr'
        );
      }
      return {
        token: `mock-jwt-ogretmen-${bulunan.id}`,
        ogretmen: {
          id: bulunan.id,
          adSoyad: bulunan.adSoyad,
          eposta: bulunan.eposta,
        },
        rol: 'ogretmen',
      };
    }

    const ham = await apiIstek<Record<string, unknown>>('/api/auth/giris', null, {
      method: 'POST',
      body: JSON.stringify({ eposta: istek.eposta.trim(), sifre: istek.sifre }),
    });
    const eslenmis = girisYanitiEsle(ham, temizEposta);
    if (!eslenmis.token) {
      throw new Error('Sunucudan geçerli bir oturum anahtarı (JWT) alınamadı.');
    }
    return eslenmis;
  },

  async dersleriGetir(ogretmenId: number, mod: VeriKaynagiModu, token: string | null): Promise<Ders[]> {
    if (mod === 'mock') {
      const db = mockDbOku();
      return db.dersler.filter((d) => d.ogretmenId === ogretmenId);
    }

    const hamListe = await apiIstek<Array<Record<string, unknown>>>('/api/dersler', token);
    return (hamListe ?? []).map(dersEsle);
  },

  async dersOgrencileriniGetir(
    dersId: number,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<Ogrenci[]> {
    if (mod === 'mock') {
      const db = mockDbOku();
      const ogrenciIdSet = new Set(
        db.dersOgrencileri.filter((x) => x.dersId === dersId).map((x) => x.ogrenciId)
      );
      return db.ogrenciler
        .filter((o) => ogrenciIdSet.has(o.id))
        .sort((a, b) => a.ogrenciNo.localeCompare(b.ogrenciNo, 'tr-TR'));
    }

    const hamListe = await apiIstek<Array<Record<string, unknown>>>(
      `/api/dersler/${dersId}/ogrenciler`,
      token
    );
    return (hamListe ?? []).map(ogrenciEsle);
  },

  /**
   * POST /api/dersler/{id}/ogrenciler
   * Kamerada kaydedilmiş (sunucuda bulunan) öğrenciyi numarasıyla derse ekler. Zaten kayıtlıysa sorun değildir.
   */
  async derseOgrenciEkle(
    dersId: number,
    ogrenciNo: string,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<Ogrenci> {
    const no = ogrenciNo.trim();
    if (!/^\d{10}$/.test(no)) {
      throw new Error('Öğrenci numarası 10 haneli olmalı ve yalnızca rakam içermeli.');
    }

    if (mod === 'mock') {
      const db = mockDbOku();
      const ogrenci = db.ogrenciler.find((o) => o.ogrenciNo === no);
      if (!ogrenci) {
        throw new Error(`${no} numaralı öğrenci bulunamadı. Önce kamera bilgisayarında kaydedilmeli.`);
      }
      if (!db.dersOgrencileri.some((x) => x.dersId === dersId && x.ogrenciId === ogrenci.id)) {
        db.dersOgrencileri.push({ dersId, ogrenciId: ogrenci.id });
        mockDbYaz(db);
      }
      return ogrenci;
    }

    const ham = await apiIstek<Record<string, unknown>>(`/api/dersler/${dersId}/ogrenciler`, token, {
      method: 'POST',
      body: JSON.stringify({ ogrenciNo: no }),
    });
    return ogrenciEsle(ham);
  },

  /**
   * DELETE /api/dersler/{id}/ogrenciler/{ogrenciId}
   * Öğrenciyi dersten çıkarır. Eski yoklama kayıtları silinmez, yeniden eklenirse görünür.
   */
  async derstenOgrenciCikar(
    dersId: number,
    ogrenciId: number,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<void> {
    if (mod === 'mock') {
      const db = mockDbOku();
      db.dersOgrencileri = db.dersOgrencileri.filter(
        (x) => !(x.dersId === dersId && x.ogrenciId === ogrenciId)
      );
      mockDbYaz(db);
      return;
    }

    await apiIstek<void>(`/api/dersler/${dersId}/ogrenciler/${ogrenciId}`, token, {
      method: 'DELETE',
    });
  },

  async dersOzetleriniGetir(
    ogretmenId: number,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<DersOzeti[]> {
    const dersler = await this.dersleriGetir(ogretmenId, mod, token);
    const tumOturumlar = await this.oturumlariListele(ogretmenId, mod, token);

    const ozetler = await Promise.all(
      dersler.map(async (ders) => {
        const ogrenciler = await this.dersOgrencileriniGetir(ders.id, mod, token);
        const dersOturumlari = tumOturumlar.filter((o) => o.dersId === ders.id);
        const acikOturum = dersOturumlari.find((o) => o.durum === 'acik') ?? null;
        const kapaliOturumlar = dersOturumlari.filter((o) => o.durum === 'kapali');

        let ortalamaKatilimYuzdesi: number | null = null;
        if (kapaliOturumlar.length > 0 && ogrenciler.length > 0) {
          if (mod === 'mock') {
            const db = mockDbOku();
            const kapaliIdSet = new Set(kapaliOturumlar.map((k) => k.id));
            const toplamYoklama = db.yoklamalar.filter((y) => kapaliIdSet.has(y.oturumId)).length;
            const toplamBeklenen = kapaliOturumlar.length * ogrenciler.length;
            ortalamaKatilimYuzdesi =
              Math.round((toplamYoklama / toplamBeklenen) * 1000) / 10;
          } else {
            // API modunda oturum özetleri ayrıca çekilir
            try {
              const yoklamaListeleri = await Promise.all(
                kapaliOturumlar.map((ot) =>
                  this.oturumDetayiGetir(ot.id, ogretmenId, mod, token)
                )
              );
              const toplamGelen = yoklamaListeleri.reduce((acc, x) => acc + x.gelenSayisi, 0);
              const toplamBeklenen = kapaliOturumlar.length * ogrenciler.length;
              ortalamaKatilimYuzdesi =
                Math.round((toplamGelen / toplamBeklenen) * 1000) / 10;
            } catch {
              ortalamaKatilimYuzdesi = null;
            }
          }
        }

        return {
          ...ders,
          ogrenciSayisi: ogrenciler.length,
          kapaliOturumSayisi: kapaliOturumlar.length,
          ortalamaKatilimYuzdesi,
          acikOturum,
        };
      })
    );

    return ozetler;
  },

  async oturumlariListele(
    ogretmenId: number,
    mod: VeriKaynagiModu,
    token: string | null,
    dersId?: number
  ): Promise<Oturum[]> {
    if (mod === 'mock') {
      const db = mockDbOku();
      const ogretmenDersIdleri = new Set(
        db.dersler.filter((d) => d.ogretmenId === ogretmenId).map((d) => d.id)
      );
      return db.oturumlar
        .filter((o) => ogretmenDersIdleri.has(o.dersId) && (!dersId || o.dersId === dersId))
        .sort((a, b) => b.baslangic.localeCompare(a.baslangic));
    }

    // API modunda önce GET /api/oturumlar (?dersId=...), bulunamazsa ders bazlı uç denenir
    try {
      const sorgu = dersId ? `?dersId=${encodeURIComponent(String(dersId))}` : '';
      const hamListe = await apiIstek<Array<Record<string, unknown>>>(
        `/api/oturumlar${sorgu}`,
        token
      );
      return (hamListe ?? [])
        .map(oturumEsle)
        .sort((a, b) => b.baslangic.localeCompare(a.baslangic));
    } catch {
      const dersler = await this.dersleriGetir(ogretmenId, mod, token);
      const hedefDersler = dersId ? dersler.filter((d) => d.id === dersId) : dersler;
      const sonuclar: Oturum[] = [];
      for (const ders of hedefDersler) {
        try {
          const ham = await apiIstek<Array<Record<string, unknown>>>(
            `/api/dersler/${ders.id}/oturumlar`,
            token
          );
          sonuclar.push(...(ham ?? []).map(oturumEsle));
        } catch {
          // Sunucu bu ucu henüz açmamışsa boş geçilir
        }
      }
      return sonuclar.sort((a, b) => b.baslangic.localeCompare(a.baslangic));
    }
  },

  async gecmisOturumDetaylariniListele(
    ogretmenId: number,
    mod: VeriKaynagiModu,
    token: string | null,
    dersId?: number
  ): Promise<OturumDetayi[]> {
    const dersler = await this.dersleriGetir(ogretmenId, mod, token);
    const dersMap = new Map(dersler.map((d) => [d.id, d]));
    const oturumlar = await this.oturumlariListele(ogretmenId, mod, token, dersId);

    if (mod === 'mock') {
      const db = mockDbOku();
      return oturumlar
        .map((ot) => {
          const ders = dersMap.get(ot.dersId);
          if (!ders) return null;
          const ogrenciIdSet = new Set(
            db.dersOgrencileri.filter((x) => x.dersId === ders.id).map((x) => x.ogrenciId)
          );
          const dersOgrencileri = db.ogrenciler.filter((o) => ogrenciIdSet.has(o.id));
          const yoklamalar = db.yoklamalar.filter((y) => y.oturumId === ot.id);
          return oturumDetayiOlustur(ot, ders, dersOgrencileri, yoklamalar);
        })
        .filter((x): x is OturumDetayi => x !== null);
    }

    const detaylar = await Promise.all(
      oturumlar.map((ot) => this.oturumDetayiGetir(ot.id, ogretmenId, mod, token))
    );
    return detaylar;
  },

  async oturumBaslat(
    dersId: number,
    ogretmenId: number,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<Oturum> {
    if (mod === 'mock') {
      const db = mockDbOku();
      const ders = db.dersler.find((d) => d.id === dersId && d.ogretmenId === ogretmenId);
      if (!ders) {
        throw new Error('Bu derste oturum başlatma yetkiniz bulunmuyor.');
      }

      const mevcutAcik = db.oturumlar.find((o) => o.durum === 'acik');
      if (mevcutAcik) {
        const acikDers = db.dersler.find((d) => d.id === mevcutAcik.dersId);
        throw new Error(
          `Halihazırda açık bir yoklama oturumu var (${acikDers?.kod ?? 'Oturum #' + mevcutAcik.id}). Yeni oturum açmadan önce mevcut oturumu kapatın.`
        );
      }

      const yeniId = db.oturumlar.reduce((maks, o) => Math.max(maks, o.id), 0) + 1;
      const yeniOturum: Oturum = {
        id: yeniId,
        dersId,
        baslangic: simdiTrIso(),
        bitis: null,
        durum: 'acik',
      };

      db.oturumlar.push(yeniOturum);
      mockDbYaz(db);
      return yeniOturum;
    }

    const ham = await apiIstek<Record<string, unknown>>('/api/oturumlar', token, {
      method: 'POST',
      body: JSON.stringify({ dersId }),
    });
    return oturumEsle(ham);
  },

  async oturumBitir(
    oturumId: number,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<Oturum> {
    if (mod === 'mock') {
      const db = mockDbOku();
      const oturum = db.oturumlar.find((o) => o.id === oturumId);
      if (!oturum) {
        throw new Error('Kapatılacak oturum bulunamadı.');
      }
      oturum.durum = 'kapali';
      oturum.bitis = oturum.bitis ?? simdiTrIso();
      mockDbYaz(db);
      return { ...oturum };
    }

    const ham = await apiIstek<Record<string, unknown>>(
      `/api/oturumlar/${oturumId}/bitir`,
      token,
      { method: 'POST' }
    );
    return ham ? oturumEsle(ham) : {
      id: oturumId,
      dersId: 0,
      baslangic: simdiTrIso(),
      bitis: simdiTrIso(),
      durum: 'kapali',
    };
  },

  async oturumDetayiGetir(
    oturumId: number,
    ogretmenId: number,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<OturumDetayi> {
    if (mod === 'mock') {
      const db = mockDbOku();
      const oturum = db.oturumlar.find((o) => o.id === oturumId);
      if (!oturum) {
        throw new Error(`Oturum bulunamadı (#${oturumId}).`);
      }
      const ders = db.dersler.find(
        (d) => d.id === oturum.dersId && d.ogretmenId === ogretmenId
      );
      if (!ders) {
        throw new Error('Bu oturumu görüntüleme yetkiniz bulunmuyor.');
      }
      const ogrenciIdSet = new Set(
        db.dersOgrencileri.filter((x) => x.dersId === ders.id).map((x) => x.ogrenciId)
      );
      const dersOgrencileri = db.ogrenciler.filter((o) => ogrenciIdSet.has(o.id));
      const oturumYoklamalari = db.yoklamalar.filter((y) => y.oturumId === oturum.id);
      return oturumDetayiOlustur(oturum, ders, dersOgrencileri, oturumYoklamalari);
    }

    // API modunda GET /api/oturumlar/{id}/yoklama hem ham Yoklama[] hem de sarmalanmış nesne dönebilir
    const hamYanit = await apiIstek<unknown>(`/api/oturumlar/${oturumId}/yoklama`, token);
    const dersler = await this.dersleriGetir(ogretmenId, mod, token);
    const oturumlar = await this.oturumlariListele(ogretmenId, mod, token);

    let oturum = oturumlar.find((o) => o.id === oturumId) ?? null;
    let yoklamaDizisi: Array<Record<string, unknown>> = [];

    if (Array.isArray(hamYanit)) {
      yoklamaDizisi = hamYanit as Array<Record<string, unknown>>;
    } else if (hamYanit && typeof hamYanit === 'object') {
      const nesne = hamYanit as Record<string, unknown>;
      if (nesne.oturum || nesne.Oturum) {
        oturum = oturumEsle((nesne.oturum ?? nesne.Oturum) as Record<string, unknown>);
      }
      const adayListe =
        nesne.yoklama ??
        nesne.Yoklama ??
        nesne.kayitlar ??
        nesne.Kayitlar ??
        nesne.ogrenciler ??
        nesne.Ogrenciler;
      if (Array.isArray(adayListe)) {
        yoklamaDizisi = adayListe as Array<Record<string, unknown>>;
      }
    }

    if (!oturum) {
      throw new Error(`Oturum bilgisi alınamadı (#${oturumId}).`);
    }

    const ders = dersler.find((d) => d.id === oturum!.dersId);
    if (!ders) {
      throw new Error('Oturuma ait ders bilgisi bulunamadı.');
    }

    const dersOgrencileri = await this.dersOgrencileriniGetir(ders.id, mod, token);

    // Eğer K2 kişi bazlı { ogrenciId, geldi, zaman, kaynak, mesafe } listesi döndürüyorsa:
    const kisiBazliMi =
      yoklamaDizisi.length > 0 &&
      ('geldi' in yoklamaDizisi[0] || 'Geldi' in yoklamaDizisi[0]);

    if (kisiBazliMi) {
      const kayitlar: YoklamaKaydi[] = yoklamaDizisi
        .filter((satir) => Boolean(satir.geldi ?? satir.Geldi))
        .map((satir, idx) => ({
          id: Number(satir.id ?? satir.Id ?? idx + 1),
          oturumId,
          ogrenciId: Number(satir.ogrenciId ?? satir.OgrenciId),
          zaman: String(satir.zaman ?? satir.Zaman ?? simdiTrIso()),
          kaynak: kaynakNormallestir(satir.kaynak ?? satir.Kaynak ?? 'kamera'),
          mesafe:
            satir.mesafe === null || satir.Mesafe === null || (satir.mesafe === undefined && satir.Mesafe === undefined)
              ? null
              : Number(satir.mesafe ?? satir.Mesafe),
        }));
      return oturumDetayiOlustur(oturum, ders, dersOgrencileri, kayitlar);
    }

    const eslenmisYoklamalar = yoklamaDizisi.map(yoklamaKaydiEsle);
    return oturumDetayiOlustur(oturum, ders, dersOgrencileri, eslenmisYoklamalar);
  },

  /**
   * PUT /api/oturumlar/{id}/yoklama/{ogrenciId}
   * Öğretmen yanlış tanımayı geri alır (`geldi: false`) ya da tanınmayan/rızasız öğrenciyi elle işaretler (`geldi: true`).
   */
  async elleYoklamaDuzelt(
    oturumId: number,
    ogrenciId: number,
    geldi: boolean,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<void> {
    if (mod === 'mock') {
      const db = mockDbOku();
      const mevcutIndeks = db.yoklamalar.findIndex(
        (y) => y.oturumId === oturumId && y.ogrenciId === ogrenciId
      );

      if (geldi) {
        const simdi = simdiTrIso();
        if (mevcutIndeks >= 0) {
          db.yoklamalar[mevcutIndeks] = {
            ...db.yoklamalar[mevcutIndeks],
            zaman: simdi,
            kaynak: 'elle',
            mesafe: null,
          };
        } else {
          const yeniId = db.yoklamalar.reduce((maks, y) => Math.max(maks, y.id), 0) + 1;
          db.yoklamalar.push({
            id: yeniId,
            oturumId,
            ogrenciId,
            zaman: simdi,
            kaynak: 'elle',
            mesafe: null,
          });
        }
      } else if (mevcutIndeks >= 0) {
        db.yoklamalar.splice(mevcutIndeks, 1);
      }

      mockDbYaz(db);
      return;
    }

    await apiIstek<unknown>(`/api/oturumlar/${oturumId}/yoklama/${ogrenciId}`, token, {
      method: 'PUT',
      body: JSON.stringify({ geldi, kaynak: 'elle' }),
    });
  },

  /**
   * Yalnızca Sahte Veri modunda test amacıyla kullanılır:
   * Açık oturumda KVKK açık rızası bulunan (RizaTarihi !== null) ve henüz gelmemiş
   * bir öğrenciyi kamera tanımış gibi kaydedip `YoklamaAlindi` SignalR olayını tetikler.
   */
  mockKameraTanimasiSimuleEt(oturumId: number, belirliOgrenciId?: number): OgrenciYoklamaSatiri | null {
    const db = mockDbOku();
    const oturum = db.oturumlar.find((o) => o.id === oturumId && o.durum === 'acik');
    if (!oturum) return null;

    const dersOgrenciSet = new Set(
      db.dersOgrencileri.filter((x) => x.dersId === oturum.dersId).map((x) => x.ogrenciId)
    );
    const mevcutGelenSet = new Set(
      db.yoklamalar.filter((y) => y.oturumId === oturumId).map((y) => y.ogrenciId)
    );

    // KVKK gereği rızası olmayan (RizaTarihi === null) öğrencinin kamerada yüz kaydı yoktur
    const uygunAdaylar = db.ogrenciler.filter(
      (o) =>
        dersOgrenciSet.has(o.id) &&
        !mevcutGelenSet.has(o.id) &&
        o.rizaTarihi !== null &&
        (!belirliOgrenciId || o.id === belirliOgrenciId)
    );

    if (uygunAdaylar.length === 0) {
      return null;
    }

    const secilen = uygunAdaylar[Math.floor(Math.random() * uygunAdaylar.length)];
    // Classifier_Train.cs LBPH eşiği 80, ornek-veri.json aralığı 35–75
    const rastgeleMesafe = Math.round((36 + Math.random() * 36) * 10) / 10;
    const simdi = simdiTrIso();
    const yeniId = db.yoklamalar.reduce((maks, y) => Math.max(maks, y.id), 0) + 1;

    db.yoklamalar.push({
      id: yeniId,
      oturumId,
      ogrenciId: secilen.id,
      zaman: simdi,
      kaynak: 'kamera',
      mesafe: rastgeleMesafe,
    });
    mockDbYaz(db);

    yerelYoklamaOlayiYayinla({
      id: yeniId,
      oturumId,
      ogrenciId: secilen.id,
      ogrenciNo: secilen.ogrenciNo,
      adSoyad: secilen.adSoyad,
      zaman: simdi,
      kaynak: 'kamera',
      mesafe: rastgeleMesafe,
    });

    return {
      ogrenciId: secilen.id,
      ogrenciNo: secilen.ogrenciNo,
      adSoyad: secilen.adSoyad,
      rizaTarihi: secilen.rizaTarihi,
      geldi: true,
      zaman: simdi,
      kaynak: 'kamera',
      mesafe: rastgeleMesafe,
    };
  },
};
