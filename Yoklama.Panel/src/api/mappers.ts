import type {
  Ders,
  GirisYaniti,
  Ogrenci,
  Ogretmen,
  Oturum,
  OturumDurumu,
  YoklamaAlindiOlayi,
  YoklamaKaydi,
  YoklamaKaynagi,
} from './swagger-types';

type HamNesne = Record<string, unknown>;

export function sayiAl(nesne: HamNesne, ...anahtarlar: string[]): number {
  for (const k of anahtarlar) {
    const deger = nesne[k];
    if (typeof deger === 'number' && !Number.isNaN(deger)) return deger;
    if (typeof deger === 'string' && deger.trim() !== '' && !Number.isNaN(Number(deger))) {
      return Number(deger);
    }
  }
  return 0;
}

export function metinAl(nesne: HamNesne, ...anahtarlar: string[]): string {
  for (const k of anahtarlar) {
    const deger = nesne[k];
    if (typeof deger === 'string') return deger;
  }
  return '';
}

function opsiyonelMetinAl(nesne: HamNesne, ...anahtarlar: string[]): string | null {
  for (const k of anahtarlar) {
    const deger = nesne[k];
    if (deger === null) return null;
    if (typeof deger === 'string' && deger.trim() !== '') return deger;
  }
  return null;
}

function opsiyonelSayiAl(nesne: HamNesne, ...anahtarlar: string[]): number | null {
  for (const k of anahtarlar) {
    const deger = nesne[k];
    if (deger === null) return null;
    if (typeof deger === 'number' && !Number.isNaN(deger)) return deger;
    if (typeof deger === 'string' && deger.trim() !== '' && !Number.isNaN(Number(deger))) {
      return Number(deger);
    }
  }
  return null;
}

export function oturumDurumuNormallestir(deger: unknown): OturumDurumu {
  if (typeof deger === 'boolean') {
    return deger ? 'acik' : 'kapali';
  }
  const metin = String(deger ?? '')
    .trim()
    .toLocaleLowerCase('tr-TR')
    .replace('ç', 'c')
    .replace('ı', 'i');
  if (metin === 'acik' || metin === 'open' || metin === 'aktif' || metin === '1') {
    return 'acik';
  }
  return 'kapali';
}

export function kaynakNormallestir(deger: unknown): YoklamaKaynagi {
  const metin = String(deger ?? '')
    .trim()
    .toLocaleLowerCase('tr-TR');
  if (metin === 'elle' || metin === 'manuel' || metin === 'manual') {
    return 'elle';
  }
  return 'kamera';
}

export function ogretmenEsle(ham: HamNesne): Ogretmen {
  return {
    id: sayiAl(ham, 'id', 'Id', 'ogretmenId', 'OgretmenId'),
    adSoyad: metinAl(ham, 'adSoyad', 'AdSoyad', 'fullName', 'FullName'),
    eposta: metinAl(ham, 'eposta', 'Eposta', 'email', 'Email'),
  };
}

export function girisYanitiEsle(ham: HamNesne, varsayilanEposta: string): GirisYaniti {
  const token = metinAl(ham, 'token', 'Token', 'accessToken', 'AccessToken', 'jwt');
  const hamOgretmen = (ham.ogretmen ?? ham.Ogretmen ?? ham.kullanici ?? ham.user) as
    | HamNesne
    | undefined;

  const ogretmen: Ogretmen = hamOgretmen
    ? ogretmenEsle(hamOgretmen)
    : {
        id: sayiAl(ham, 'ogretmenId', 'OgretmenId', 'id', 'Id') || 1,
        adSoyad: metinAl(ham, 'adSoyad', 'AdSoyad') || varsayilanEposta,
        eposta: metinAl(ham, 'eposta', 'Eposta') || varsayilanEposta,
      };

  const rol = metinAl(ham, 'rol', 'Rol') === 'mudur' ? 'mudur' : 'ogretmen';

  return { token, ogretmen, rol };
}

export function dersEsle(ham: HamNesne): Ders {
  return {
    id: sayiAl(ham, 'id', 'Id'),
    kod: metinAl(ham, 'kod', 'Kod', 'code', 'Code'),
    ad: metinAl(ham, 'ad', 'Ad', 'name', 'Name'),
    ogretmenId: sayiAl(ham, 'ogretmenId', 'OgretmenId', 'instructorId', 'InstructorId'),
  };
}

export function ogrenciEsle(ham: HamNesne): Ogrenci {
  return {
    id: sayiAl(ham, 'id', 'Id', 'ogrenciId', 'OgrenciId'),
    ogrenciNo: metinAl(ham, 'ogrenciNo', 'OgrenciNo', 'studentNo', 'StudentNo'),
    adSoyad: metinAl(ham, 'adSoyad', 'AdSoyad', 'fullName', 'FullName'),
    rizaTarihi: opsiyonelMetinAl(ham, 'rizaTarihi', 'RizaTarihi', 'givenAt', 'GivenAt'),
  };
}

export function oturumEsle(ham: HamNesne): Oturum {
  return {
    id: sayiAl(ham, 'id', 'Id', 'oturumId', 'OturumId'),
    dersId: sayiAl(ham, 'dersId', 'DersId', 'courseId', 'CourseId'),
    baslangic: metinAl(ham, 'baslangic', 'Baslangic', 'startTime', 'StartTime'),
    bitis: opsiyonelMetinAl(ham, 'bitis', 'Bitis', 'endTime', 'EndTime'),
    durum: oturumDurumuNormallestir(ham.durum ?? ham.Durum ?? ham.status ?? ham.Status),
  };
}

export function yoklamaKaydiEsle(ham: HamNesne): YoklamaKaydi {
  return {
    id: sayiAl(ham, 'id', 'Id'),
    oturumId: sayiAl(ham, 'oturumId', 'OturumId', 'sessionId', 'SessionId'),
    ogrenciId: sayiAl(ham, 'ogrenciId', 'OgrenciId', 'studentId', 'StudentId'),
    zaman: metinAl(ham, 'zaman', 'Zaman', 'time', 'Time'),
    kaynak: kaynakNormallestir(ham.kaynak ?? ham.Kaynak ?? ham.method ?? ham.Method),
    mesafe: opsiyonelSayiAl(ham, 'mesafe', 'Mesafe', 'confidence', 'Confidence'),
  };
}

export function yoklamaAlindiOlayiEsle(ham: HamNesne): YoklamaAlindiOlayi {
  return {
    id: sayiAl(ham, 'id', 'Id') || undefined,
    oturumId: sayiAl(ham, 'oturumId', 'OturumId'),
    ogrenciId: sayiAl(ham, 'ogrenciId', 'OgrenciId'),
    ogrenciNo: metinAl(ham, 'ogrenciNo', 'OgrenciNo') || undefined,
    adSoyad: metinAl(ham, 'adSoyad', 'AdSoyad') || undefined,
    zaman: metinAl(ham, 'zaman', 'Zaman') || simdiTrIso(),
    kaynak: kaynakNormallestir(ham.kaynak ?? ham.Kaynak),
    mesafe: opsiyonelSayiAl(ham, 'mesafe', 'Mesafe'),
  };
}

/** Türkiye saat dilimine (+03:00) uygun ISO 8601 zaman damgası üretir (ornek-veri.json ile tutarlı) */
export function simdiTrIso(tarih: Date = new Date()): string {
  const trMs = tarih.getTime() + 3 * 60 * 60 * 1000;
  const tr = new Date(trMs);
  const pad = (n: number) => String(n).padStart(2, '0');
  return (
    `${tr.getUTCFullYear()}-${pad(tr.getUTCMonth() + 1)}-${pad(tr.getUTCDate())}` +
    `T${pad(tr.getUTCHours())}:${pad(tr.getUTCMinutes())}:${pad(tr.getUTCSeconds())}+03:00`
  );
}
