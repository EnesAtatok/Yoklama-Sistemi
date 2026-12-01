import { metinAl, sayiAl } from './mappers';
import type { DersRaporOgrenci, DersRaporu } from './raporTipleri';

type HamNesne = Record<string, unknown>;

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
