/**
 * Rapor veri katmanı (K4): ders devam raporu ve dışa aktarma.
 *
 * Sahte veri modu ve API modu aynı tipte sonuç döner; sayfalar hangi modda olduklarını bilmek zorunda değildir.
 * - API modu: GET /api/raporlar/ders/{id} ve GET /api/raporlar/ders/{id}/excel (K2).
 * - Sahte mod: rapor, mock veritabanından RaporServisi.cs ile aynı kurallarla hesaplanır; dışa aktarma CSV'dir.
 */
import { apiIstek, apiYanitAl, mockDbOku, panelServisi, type VeriKaynagiModu } from './istemci';
import { dersRaporuEsle, oturumOgrenciKayitlariEsle, type OturumOgrenciKaydi } from './raporEsleyici';
import type {
  DersRaporOgrenci,
  DersRaporu,
  OgrenciDevamDetayi,
  OgrenciOturumSatiri,
} from './raporTipleri';
import type { Oturum } from './swagger-types';
import { dosyaAdiCoz, yedekRaporDosyaAdi } from '../utils/dosya';
import { kisaTarihBicimle, saatDakikaBicimle } from '../utils/tarih';

type MockVeritabani = ReturnType<typeof mockDbOku>;

/**
 * Yarıyı çifte yuvarlar (banker's rounding): 2.25 → 2.2, 2.35 → 2.4, 2.5 → 2.
 *
 * Neden gerekli: K2 yüzdeyi C#'ta `Math.Round(x, 1)` ile hesaplar ve .NET'in varsayılanı
 * MidpointRounding.ToEven'dır. JavaScript'in Math.round'u ise yarıyı her zaman yukarı yuvarlar
 * (2.25 → 2.3). Sahte modun sayıları API ile birebir aynı olsun diye .NET'in yaptığı adımlar
 * aynen uygulanır: değer 10^basamak ile çarpılır, tam sayıya çifte yuvarlanır, geri bölünür.
 * Aynı IEEE 754 işlemleri aynı sırayla yapıldığı için sonuç bit düzeyinde aynıdır.
 */
export function yuvarlaCift(x: number, basamak: number): number {
  const carpan = 10 ** basamak;
  const olcekli = x * carpan;
  const taban = Math.floor(olcekli);
  const fark = olcekli - taban;
  let yuvarlanmis: number;
  if (fark > 0.5) {
    yuvarlanmis = taban + 1;
  } else if (fark < 0.5) {
    yuvarlanmis = taban;
  } else {
    yuvarlanmis = taban % 2 === 0 ? taban : taban + 1;
  }
  return yuvarlanmis / carpan;
}

/**
 * Sahte modda raporu RaporServisi.VeriAsync + RaporVerisi.Ozet() ile aynı kurallarla hesaplar:
 * - ders öğretmene ait değilse API gibi "Ders bulunamadı." (API 404 DERS_BULUNAMADI)
 * - yalnızca kapalı oturumlar sayılır (açık oturum bitene kadar rapora girmez)
 * - yalnızca şu an derse kayıtlı öğrenciler; dersten çıkarılanların eski kayıtları sayılmaz
 * - kaydı olan oturum = katıldı (mock'ta "gelmedi" düzeltmesi kaydı sildiği için kayıt = geldi)
 * - devamsızlık = toplam - katıldığı; yüzde bir ondalık, çifte yuvarlanmış; toplam 0 ise 0
 * - öğrenciler OgrenciNo'ya göre sıralı (sıralı karşılaştırma, SQLite'ın ORDER BY'ı gibi)
 */
function mockDersRaporuHesapla(db: MockVeritabani, dersId: number, ogretmenId: number): DersRaporu {
  const ders = db.dersler.find((d) => d.id === dersId && d.ogretmenId === ogretmenId);
  if (!ders) {
    throw new Error('Ders bulunamadı.');
  }

  const kapaliOturumIdleri = new Set(
    db.oturumlar.filter((o) => o.dersId === dersId && o.durum === 'kapali').map((o) => o.id)
  );
  const toplam = kapaliOturumIdleri.size;

  const kayitliOgrenciIdleri = new Set(
    db.dersOgrencileri.filter((x) => x.dersId === dersId).map((x) => x.ogrenciId)
  );

  // Öğrenci başına katıldığı kapalı oturumlar (aynı oturumda çift kayıt olsa bile bir kez sayılır)
  const katildigiOturumlar = new Map<number, Set<number>>();
  for (const yk of db.yoklamalar) {
    if (!kapaliOturumIdleri.has(yk.oturumId) || !kayitliOgrenciIdleri.has(yk.ogrenciId)) continue;
    const kume = katildigiOturumlar.get(yk.ogrenciId) ?? new Set<number>();
    kume.add(yk.oturumId);
    katildigiOturumlar.set(yk.ogrenciId, kume);
  }

  const ogrenciler: DersRaporOgrenci[] = db.ogrenciler
    .filter((o) => kayitliOgrenciIdleri.has(o.id))
    .sort((a, b) => (a.ogrenciNo < b.ogrenciNo ? -1 : a.ogrenciNo > b.ogrenciNo ? 1 : 0))
    .map((o) => {
      const katildi = katildigiOturumlar.get(o.id)?.size ?? 0;
      return {
        ogrenciId: o.id,
        ogrenciNo: o.ogrenciNo,
        adSoyad: o.adSoyad,
        katildigiOturumSayisi: katildi,
        devamsizlikSayisi: toplam - katildi,
        katilimYuzdesi: toplam === 0 ? 0 : yuvarlaCift((katildi * 100.0) / toplam, 1),
      };
    });

  return {
    dersId: ders.id,
    dersKod: ders.kod,
    dersAd: ders.ad,
    toplamOturumSayisi: toplam,
    ogrenciler,
  };
}

/** CSV hücresi: ; " ya da satır sonu içeriyorsa tırnaklanır, içteki tırnaklar ikilenir. */
function csvHucre(deger: string): string {
  return /[;"\r\n]/.test(deger) ? `"${deger.replace(/"/g, '""')}"` : deger;
}

/**
 * Sahte mod dışa aktarması: Türkçe Excel'in doğrudan açtığı CSV.
 * UTF-8 BOM (Türkçe karakterler için), ';' ayraç, CRLF satır sonu, yüzdede ondalık virgül.
 */
function raporCsvOlustur(rapor: DersRaporu): string {
  const satirlar = [
    ['Öğrenci No', 'Ad Soyad', 'Katıldığı', 'Devamsızlık', 'Katılım (%)'],
    ...rapor.ogrenciler.map((o) => [
      o.ogrenciNo,
      o.adSoyad,
      String(o.katildigiOturumSayisi),
      String(o.devamsizlikSayisi),
      o.katilimYuzdesi.toFixed(1).replace('.', ','),
    ]),
  ];
  return '﻿' + satirlar.map((s) => s.map(csvHucre).join(';')).join('\r\n') + '\r\n';
}

/**
 * Dosya döndüren uçlar için apiIstek karşılığı: aynı taban URL, aynı Authorization başlığı ve aynı hata
 * okuma davranışı (problem+json'daki `mesaj`) istemci.ts'deki apiYanitAl'dan gelir; yalnızca gövde
 * JSON yerine Blob olarak okunur.
 */
async function apiDosyaIstek(
  yol: string,
  token: string | null
): Promise<{ blob: Blob; contentDisposition: string | null }> {
  const yanit = await apiYanitAl(yol, token);
  return {
    blob: await yanit.blob(),
    contentDisposition: yanit.headers.get('Content-Disposition'),
  };
}

/**
 * Öğrencinin bir oturumdaki kaydı.
 * - API modu: GET /api/oturumlar/{id}/yoklama ham yanıtından. K3'ün oturumDetayiGetir'i burada kullanılmaz:
 *   `geldi: false` satırlarını ve düzeltme alanlarını (duzeltenOgretmenId, duzeltmeZamani) atıyor, ayrıca her
 *   oturum için dersleri, oturumları ve öğrencileri yeniden çekiyor.
 * - Sahte mod: K3'ün oturumDetayiGetir'i. Sahte veritabanı düzeltme bilgisini tutmaz ("gelmedi" düzeltmesi
 *   kaydı siler), bu yüzden düzeltme alanları null'dır.
 * Öğrenci oturum listesinde yoksa (beklenmez) kayıt yok sayılır.
 */
async function oturumKaydiGetir(
  oturumId: number,
  ogrenciId: number,
  ogretmenId: number,
  mod: VeriKaynagiModu,
  token: string | null
): Promise<OturumOgrenciKaydi | null> {
  if (mod === 'mock') {
    const detay = await panelServisi.oturumDetayiGetir(oturumId, ogretmenId, mod, token);
    const satir = detay.ogrenciler.find((o) => o.ogrenciId === ogrenciId);
    if (!satir) return null;
    return {
      ogrenciId,
      geldi: satir.geldi,
      zaman: satir.zaman,
      kaynak: satir.kaynak,
      duzeltenOgretmenId: null,
      duzeltmeZamani: null,
    };
  }

  const ham = await apiIstek<Record<string, unknown>>(`/api/oturumlar/${oturumId}/yoklama`, token);
  return oturumOgrenciKayitlariEsle(ham ?? {}).find((k) => k.ogrenciId === ogrenciId) ?? null;
}

/**
 * "Gelmedi olarak düzeltildi: Siz, 01.12.2026 15:27". API yalnızca düzelten öğretmenin id'sini verir;
 * öğretmen yalnızca kendi dersinin oturumunu düzeltebildiği için bu pratikte giriş yapan öğretmendir.
 */
function duzeltmeNotuOlustur(kayit: OturumOgrenciKaydi, ogretmenId: number): string | null {
  if (kayit.duzeltenOgretmenId === null && kayit.duzeltmeZamani === null) return null;
  const kim =
    kayit.duzeltenOgretmenId === null
      ? 'bilinmeyen öğretmen'
      : kayit.duzeltenOgretmenId === ogretmenId
        ? 'Siz'
        : `Öğretmen #${kayit.duzeltenOgretmenId}`;
  const ne = kayit.duzeltmeZamani
    ? `${kisaTarihBicimle(kayit.duzeltmeZamani)} ${saatDakikaBicimle(kayit.duzeltmeZamani)}`
    : 'zamanı bilinmiyor';
  return `${kayit.geldi ? 'Geldi' : 'Gelmedi'} olarak düzeltildi: ${kim}, ${ne}`;
}

function oturumSatiriOlustur(
  oturum: Oturum,
  kayit: OturumOgrenciKaydi | null,
  ogretmenId: number
): OgrenciOturumSatiri {
  const geldi = kayit?.geldi ?? false;
  const duzeltmeNotu = kayit ? duzeltmeNotuOlustur(kayit, ogretmenId) : null;
  return {
    oturumId: oturum.id,
    baslangic: oturum.baslangic,
    bitis: oturum.bitis,
    durum: oturum.durum === 'acik' ? 'devam-ediyor' : geldi ? 'geldi' : 'gelmedi',
    // "Gelmedi" düzeltmesinde kayıt ilk tanınma zamanını korur; geliş zamanı olarak gösterilmez.
    gelisZamani: geldi ? (kayit?.zaman ?? null) : null,
    kaynak: geldi ? (kayit?.kaynak ?? null) : null,
    duzeltildiMi: duzeltmeNotu !== null,
    duzeltmeNotu,
  };
}

export const raporServisi = {
  /** Dersin devam özeti. API: GET /api/raporlar/ders/{id}; sahte mod: aynı kurallarla yerel hesap. */
  async dersRaporuGetir(
    dersId: number,
    ogretmenId: number,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<DersRaporu> {
    if (mod === 'mock') {
      return mockDersRaporuHesapla(mockDbOku(), dersId, ogretmenId);
    }

    const ham = await apiIstek<Record<string, unknown>>(`/api/raporlar/ders/${dersId}`, token);
    return dersRaporuEsle(ham ?? {});
  },

  /**
   * Raporu dosya olarak verir (indirmeyi sayfa blobIndir ile yapar).
   * API: K2'nin .xlsx'i, adı Content-Disposition'dan (okunamazsa {kod}_yoklama_{tarih}.xlsx).
   * Sahte mod: aynı özetin CSV'si, adı {kod}_yoklama_{tarih}.csv.
   */
  async dersRaporuIndir(
    dersId: number,
    ogretmenId: number,
    dersKod: string,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<{ blob: Blob; dosyaAdi: string }> {
    if (mod === 'mock') {
      const rapor = await raporServisi.dersRaporuGetir(dersId, ogretmenId, mod, token);
      return {
        blob: new Blob([raporCsvOlustur(rapor)], { type: 'text/csv;charset=utf-8' }),
        dosyaAdi: yedekRaporDosyaAdi(dersKod, 'csv'),
      };
    }

    const { blob, contentDisposition } = await apiDosyaIstek(
      `/api/raporlar/ders/${dersId}/excel`,
      token
    );
    return {
      blob,
      dosyaAdi: dosyaAdiCoz(contentDisposition) ?? yedekRaporDosyaAdi(dersKod, 'xlsx'),
    };
  },

  /**
   * Bir öğrencinin bir dersteki oturum oturum devam durumu. K2'de öğrenci bazında uç olmadığı için K3'ün
   * panelServisi fonksiyonlarıyla (dersler, dersin öğrencileri, oturumlar) ve oturum yoklamalarından türetilir.
   * Sayılar ders raporuyla aynı kuraldadır: yalnızca kapalı oturumlar; kaydı olan ve "geldi" olan oturum katılımdır.
   */
  async ogrenciDevamDetayiGetir(
    dersId: number,
    ogrenciId: number,
    ogretmenId: number,
    mod: VeriKaynagiModu,
    token: string | null
  ): Promise<OgrenciDevamDetayi> {
    const [dersler, ogrenciler, oturumlar] = await Promise.all([
      panelServisi.dersleriGetir(ogretmenId, mod, token),
      // Ders öğretmene ait değilse API 404 verir; aşağıdaki ders kontrolü aynı mesajı üretir.
      panelServisi.dersOgrencileriniGetir(dersId, mod, token).catch(() => []),
      panelServisi.oturumlariListele(ogretmenId, mod, token, dersId),
    ]);

    const ders = dersler.find((d) => d.id === dersId);
    if (!ders) {
      throw new Error('Ders bulunamadı.');
    }
    const ogrenci = ogrenciler.find((o) => o.id === ogrenciId);
    if (!ogrenci) {
      throw new Error('Öğrenci bulunamadı ya da bu derse kayıtlı değil.');
    }

    const dersinOturumlari = oturumlar
      .filter((o) => o.dersId === dersId)
      .sort((a, b) => Date.parse(b.baslangic) - Date.parse(a.baslangic) || b.id - a.id);

    const kayitlar = await Promise.all(
      dersinOturumlari.map((o) => oturumKaydiGetir(o.id, ogrenciId, ogretmenId, mod, token))
    );
    const satirlar = dersinOturumlari.map((o, i) => oturumSatiriOlustur(o, kayitlar[i], ogretmenId));

    const kapalilar = satirlar.filter((s) => s.durum !== 'devam-ediyor');
    const toplam = kapalilar.length;
    const katildi = kapalilar.filter((s) => s.durum === 'geldi').length;

    return {
      ders: { id: ders.id, kod: ders.kod, ad: ders.ad },
      ogrenci: { id: ogrenci.id, ogrenciNo: ogrenci.ogrenciNo, adSoyad: ogrenci.adSoyad },
      oturumlar: satirlar,
      katildigiOturumSayisi: katildi,
      devamsizlikSayisi: toplam - katildi,
      toplamOturumSayisi: toplam,
      katilimYuzdesi: toplam === 0 ? 0 : yuvarlaCift((katildi * 100.0) / toplam, 1),
    };
  },
};
