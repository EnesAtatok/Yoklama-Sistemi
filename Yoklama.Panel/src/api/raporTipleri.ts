/**
 * Rapor tipleri (K4).
 *
 * K2'nin Yoklama.Api/Dto/RaporDtolari.cs ve docs/openapi.json şemasından (DersRaporOzetiDto,
 * DersRaporOgrenciDto) elle alındı; alan adları ve tipleri birebir aynıdır.
 * swagger-types.d.ts'e konmadı, çünkü `npm run api:tipler` o dosyanın tamamını yeniden yazar.
 *
 * Hesap kuralları (RaporServisi.cs): yalnızca kapalı oturumlar ve şu an derse kayıtlı öğrenciler sayılır;
 * kaydı olmayan ya da "gelmedi" olarak düzeltilen oturum devamsızlıktır.
 */

/** GET /api/raporlar/ders/{id} yanıtındaki öğrenci satırı (DersRaporOgrenciDto). */
export interface DersRaporOgrenci {
  ogrenciId: number;
  ogrenciNo: string;
  adSoyad: string;
  katildigiOturumSayisi: number;
  /** toplamOturumSayisi - katildigiOturumSayisi */
  devamsizlikSayisi: number;
  /** 0-100, bir ondalık. Kapalı oturum yoksa 0. */
  katilimYuzdesi: number;
}

/** GET /api/raporlar/ders/{id} yanıtı (DersRaporOzetiDto). */
export interface DersRaporu {
  dersId: number;
  dersKod: string;
  dersAd: string;
  /** Dersin kapalı oturum sayısı. */
  toplamOturumSayisi: number;
  /** Öğrenci numarasına göre sıralı. */
  ogrenciler: DersRaporOgrenci[];
}

/*
 * Öğrenci devam detayı. K2'de öğrenci bazında rapor ucu yoktur; bu tipler panelde, mevcut uçlardan
 * (GET /api/oturumlar?dersId= ve GET /api/oturumlar/{id}/yoklama) türetilen veri içindir.
 */

/** 'devam-ediyor': açık oturum; bitirilene kadar sayılara girmez. */
export type OgrenciOturumDurumu = 'geldi' | 'gelmedi' | 'devam-ediyor';

export interface OgrenciOturumSatiri {
  oturumId: number;
  baslangic: string;
  bitis: string | null;
  durum: OgrenciOturumDurumu;
  /** Yalnızca geldiyse dolu. */
  gelisZamani: string | null;
  /** Yalnızca geldiyse dolu. */
  kaynak: 'kamera' | 'elle' | null;
  /** Öğretmen kaydı elle değiştirdiyse true. Sahte mod bu bilgiyi tutmaz; orada hep false. */
  duzeltildiMi: boolean;
  /** Kim ve ne zaman düzeltti; bilinmiyorsa null. */
  duzeltmeNotu: string | null;
}

export interface OgrenciDevamDetayi {
  ders: { id: number; kod: string; ad: string };
  ogrenci: { id: number; ogrenciNo: string; adSoyad: string };
  /** En yeni oturum en üstte. Açık oturum da listelenir. */
  oturumlar: OgrenciOturumSatiri[];
  /** Aşağıdaki dört sayı yalnızca kapalı oturumlardan, ders raporuyla aynı kuralla hesaplanır. */
  katildigiOturumSayisi: number;
  devamsizlikSayisi: number;
  toplamOturumSayisi: number;
  /** 0-100, bir ondalık (yarıyı çifte yuvarlama). Kapalı oturum yoksa 0. */
  katilimYuzdesi: number;
}
