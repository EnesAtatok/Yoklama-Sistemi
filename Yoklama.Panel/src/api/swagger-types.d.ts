/**
 * Bu dosya API sözleşmesindeki (İş Bölümü ve Akış - Veritabanı ve API Taslağı) şema tiplerini tanımlar.
 * K2 sunucusu hazır olduğunda `npm run api:tipler` komutuyla Swagger'dan otomatik güncellenebilir.
 */

export type OturumDurumu = 'acik' | 'kapali';
export type YoklamaKaynagi = 'kamera' | 'elle';
export type KullaniciRolu = 'ogretmen' | 'mudur';

export interface components {
  schemas: {
    OgretmenDto: {
      id: number;
      adSoyad: string;
      eposta: string;
    };
    GirisIstegi: {
      eposta: string;
      sifre: string;
    };
    GirisYaniti: {
      token: string;
      ogretmen: components['schemas']['OgretmenDto'];
      rol: KullaniciRolu;
    };
    MudurOgretmenDto: {
      id: number;
      adSoyad: string;
      eposta: string;
    };
    MudurDersDto: {
      id: number;
      kod: string;
      ad: string;
      ogretmenId: number;
      ogretmenAdSoyad: string;
      ogrenciSayisi: number;
      acikOturumVar: boolean;
    };
    DersDto: {
      id: number;
      kod: string;
      ad: string;
      ogretmenId: number;
    };
    OgrenciDto: {
      id: number;
      ogrenciNo: string;
      adSoyad: string;
      /** KVKK açık rıza tarihi (ISO 8601). Rıza vermeyen öğrencide null'dur. */
      rizaTarihi: string | null;
    };
    OturumDto: {
      id: number;
      dersId: number;
      baslangic: string;
      bitis: string | null;
      durum: OturumDurumu;
    };
    OturumBaslatIstegi: {
      dersId: number;
    };
    YoklamaKaydiDto: {
      id: number;
      oturumId: number;
      ogrenciId: number;
      zaman: string;
      kaynak: YoklamaKaynagi;
      /** LBPH uzaklık değeri (küçük = daha emin). Elle kayıtlarda null. */
      mesafe: number | null;
    };
    ElleYoklamaDuzeltmeIstegi: {
      geldi: boolean;
      kaynak?: 'elle';
    };
    /** K4 rapor ekranlarının kullanacağı ders devamsızlık özeti sözleşmesi */
    DersRaporOzetiDto: {
      dersId: number;
      dersKod: string;
      dersAd: string;
      toplamOturumSayisi: number;
      ogrenciler: Array<{
        ogrenciId: number;
        ogrenciNo: string;
        adSoyad: string;
        katildigiOturumSayisi: number;
        devamsizlikSayisi: number;
        katilimYuzdesi: number;
      }>;
    };
  };
}

export interface paths {
  '/api/auth/giris': {
    post: {
      requestBody: { content: { 'application/json': components['schemas']['GirisIstegi'] } };
      responses: { 200: { content: { 'application/json': components['schemas']['GirisYaniti'] } } };
    };
  };
  '/api/dersler': {
    get: {
      responses: { 200: { content: { 'application/json': components['schemas']['DersDto'][] } } };
    };
  };
  '/api/dersler/{id}/ogrenciler': {
    get: {
      parameters: { path: { id: number } };
      responses: { 200: { content: { 'application/json': components['schemas']['OgrenciDto'][] } } };
    };
  };
  '/api/oturumlar': {
    get: {
      parameters: { query?: { dersId?: number } };
      responses: { 200: { content: { 'application/json': components['schemas']['OturumDto'][] } } };
    };
    post: {
      requestBody: { content: { 'application/json': components['schemas']['OturumBaslatIstegi'] } };
      responses: { 200: { content: { 'application/json': components['schemas']['OturumDto'] } } };
    };
  };
  '/api/oturumlar/{id}/bitir': {
    post: {
      parameters: { path: { id: number } };
      responses: { 200: { content: { 'application/json': components['schemas']['OturumDto'] } } };
    };
  };
  '/api/oturumlar/{id}/yoklama': {
    get: {
      parameters: { path: { id: number } };
      responses: { 200: { content: { 'application/json': components['schemas']['YoklamaKaydiDto'][] } } };
    };
  };
  '/api/oturumlar/{id}/yoklama/{ogrenciId}': {
    put: {
      parameters: { path: { id: number; ogrenciId: number } };
      requestBody: {
        content: { 'application/json': components['schemas']['ElleYoklamaDuzeltmeIstegi'] };
      };
      responses: { 200: { content: { 'application/json': components['schemas']['YoklamaKaydiDto'] | null } } };
    };
  };
  '/api/raporlar/ders/{id}': {
    get: {
      parameters: { path: { id: number } };
      responses: { 200: { content: { 'application/json': components['schemas']['DersRaporOzetiDto'] } } };
    };
  };
  '/api/raporlar/ders/{id}/excel': {
    get: {
      parameters: { path: { id: number } };
      responses: { 200: { content: { 'application/octet-stream': Blob } } };
    };
  };
}

// Uygulama içinde kullanılan temel tipler
export type Ogretmen = components['schemas']['OgretmenDto'];
export type MudurOgretmeni = components['schemas']['MudurOgretmenDto'];
export type MudurDersi = components['schemas']['MudurDersDto'];
export type GirisIstegi = components['schemas']['GirisIstegi'];
export type GirisYaniti = components['schemas']['GirisYaniti'];
export type Ders = components['schemas']['DersDto'];
export type Ogrenci = components['schemas']['OgrenciDto'];
export type Oturum = components['schemas']['OturumDto'];
export type YoklamaKaydi = components['schemas']['YoklamaKaydiDto'];

/** Panel ekranlarında zenginleştirilmiş ders kartı modeli */
export interface DersOzeti extends Ders {
  ogrenciSayisi: number;
  kapaliOturumSayisi: number;
  ortalamaKatilimYuzdesi: number | null;
  acikOturum: Oturum | null;
}

/** Oturum ekranında her öğrenci satırının birleşik görünümü */
export interface OgrenciYoklamaSatiri {
  ogrenciId: number;
  ogrenciNo: string;
  adSoyad: string;
  rizaTarihi: string | null;
  geldi: boolean;
  zaman: string | null;
  kaynak: YoklamaKaynagi | null;
  mesafe: number | null;
}

/** Oturum detay ve geçmiş oturum listesi için özetli oturum modeli */
export interface OturumDetayi {
  oturum: Oturum;
  ders: Ders;
  ogrenciler: OgrenciYoklamaSatiri[];
  toplamOgrenci: number;
  gelenSayisi: number;
  elleSayisi: number;
  kameraSayisi: number;
  katilimYuzdesi: number;
}

/** SignalR /hub/yoklama üzerinden YoklamaAlindi olayının taşıdığı veri */
export interface YoklamaAlindiOlayi {
  id?: number;
  oturumId: number;
  ogrenciId: number;
  ogrenciNo?: string;
  adSoyad?: string;
  zaman: string;
  kaynak: YoklamaKaynagi;
  mesafe: number | null;
}
