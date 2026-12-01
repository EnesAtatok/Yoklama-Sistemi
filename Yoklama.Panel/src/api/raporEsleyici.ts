import { kaynakNormallestir, metinAl, sayiAl } from './mappers';
import type { DersRaporOgrenci, DersRaporu } from './raporTipleri';

type HamNesne = Record<string, unknown>;

/**
 * GET /api/oturumlar/{id}/yoklama yanıtındaki bir öğrenci satırı (K2: OgrenciYoklamaSatiriDto), yalnızca
 * öğrenci devam detayının kullandığı alanlar. K3'ün oturumDetayiGetir'i `geldi: false` satırlarını ve
 * düzeltme alanlarını attığı için düzeltme notu bu eşleyiciyle okunur.
 */
export interface OturumOgrenciKaydi {
  ogrenciId: number;
  geldi: boolean;
  /** Kaydın ilk zamanı; kayıt yoksa null. "Gelmedi" düzeltmesinde de ilk tanınma zamanı korunur. */
  zaman: string | null;
  /** Kayıt yoksa null. */
  kaynak: 'kamera' | 'elle' | null;
  duzeltenOgretmenId: number | null;
  duzeltmeZamani: string | null;
}

export function oturumOgrenciKaydiEsle(ham: HamNesne): OturumOgrenciKaydi {
  const hamKaynak = ham.kaynak ?? ham.Kaynak;
  const duzeltenId = sayiAl(ham, 'duzeltenOgretmenId', 'DuzeltenOgretmenId');
  return {
    ogrenciId: sayiAl(ham, 'ogrenciId', 'OgrenciId'),
    geldi: Boolean(ham.geldi ?? ham.Geldi),
    zaman: metinAl(ham, 'zaman', 'Zaman') || null,
    kaynak: hamKaynak === null || hamKaynak === undefined ? null : kaynakNormallestir(hamKaynak),
    duzeltenOgretmenId: duzeltenId > 0 ? duzeltenId : null,
    duzeltmeZamani: metinAl(ham, 'duzeltmeZamani', 'DuzeltmeZamani') || null,
  };
}

/** Oturum yoklama yanıtından öğrenci satırlarını çıkarır. */
export function oturumOgrenciKayitlariEsle(ham: HamNesne): OturumOgrenciKaydi[] {
  const liste = ham.ogrenciler ?? ham.Ogrenciler;
  return Array.isArray(liste) ? (liste as HamNesne[]).map(oturumOgrenciKaydiEsle) : [];
}

export function dersRaporOgrenciEsle(ham: HamNesne): DersRaporOgrenci {
  return {
    ogrenciId: sayiAl(ham, 'ogrenciId', 'OgrenciId'),
    ogrenciNo: metinAl(ham, 'ogrenciNo', 'OgrenciNo'),
    adSoyad: metinAl(ham, 'adSoyad', 'AdSoyad'),
    katildigiOturumSayisi: sayiAl(ham, 'katildigiOturumSayisi', 'KatildigiOturumSayisi'),
    devamsizlikSayisi: sayiAl(ham, 'devamsizlikSayisi', 'DevamsizlikSayisi'),
    katilimYuzdesi: sayiAl(ham, 'katilimYuzdesi', 'KatilimYuzdesi'),
  };
}

export function dersRaporuEsle(ham: HamNesne): DersRaporu {
  const hamOgrenciler = ham.ogrenciler ?? ham.Ogrenciler;
  return {
    dersId: sayiAl(ham, 'dersId', 'DersId'),
    dersKod: metinAl(ham, 'dersKod', 'DersKod'),
    dersAd: metinAl(ham, 'dersAd', 'DersAd'),
    toplamOturumSayisi: sayiAl(ham, 'toplamOturumSayisi', 'ToplamOturumSayisi'),
    ogrenciler: Array.isArray(hamOgrenciler)
      ? (hamOgrenciler as HamNesne[]).map(dersRaporOgrenciEsle)
      : [],
  };
}
