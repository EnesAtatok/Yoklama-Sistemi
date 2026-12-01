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
