const trTarihBicimleyici = new Intl.DateTimeFormat('tr-TR', {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  weekday: 'long',
  timeZone: 'Europe/Istanbul',
});

const trKisaTarihBicimleyici = new Intl.DateTimeFormat('tr-TR', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  timeZone: 'Europe/Istanbul',
});

const trSaatDakikaBicimleyici = new Intl.DateTimeFormat('tr-TR', {
  hour: '2-digit',
  minute: '2-digit',
  hour12: false,
  timeZone: 'Europe/Istanbul',
});

const trTamSaatBicimleyici = new Intl.DateTimeFormat('tr-TR', {
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  hour12: false,
  timeZone: 'Europe/Istanbul',
});

export function uzunTarihBicimle(iso: string | null | undefined): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return trTarihBicimleyici.format(d);
}

export function kisaTarihBicimle(iso: string | null | undefined): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return trKisaTarihBicimleyici.format(d);
}

export function saatDakikaBicimle(iso: string | null | undefined): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return trSaatDakikaBicimleyici.format(d);
}

export function tamSaatBicimle(iso: string | null | undefined): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return trTamSaatBicimleyici.format(d);
}

export function gecenSureBicimle(baslangicIso: string, simdiMs: number = Date.now()): string {
  const basMs = new Date(baslangicIso).getTime();
  if (Number.isNaN(basMs)) return '00:00';
  const farkSn = Math.max(0, Math.floor((simdiMs - basMs) / 1000));
  const saat = Math.floor(farkSn / 3600);
  const dakika = Math.floor((farkSn % 3600) / 60);
  const saniye = farkSn % 60;
  const pad = (n: number) => String(n).padStart(2, '0');
  if (saat > 0) {
    return `${pad(saat)}:${pad(dakika)}:${pad(saniye)}`;
  }
  return `${pad(dakika)}:${pad(saniye)}`;
}

export function gecikmeDakikasiHesapla(
  oturumBaslangicIso: string,
  yoklamaZamaniIso: string | null
): number | null {
  if (!yoklamaZamaniIso) return null;
  const basMs = new Date(oturumBaslangicIso).getTime();
  const yokMs = new Date(yoklamaZamaniIso).getTime();
  if (Number.isNaN(basMs) || Number.isNaN(yokMs)) return null;
  return Math.max(0, Math.round((yokMs - basMs) / 60000));
}

export function yuzdeBicimle(deger: number | null | undefined): string {
  if (deger === null || deger === undefined || Number.isNaN(deger)) return '—';
  return `%${deger.toLocaleString('tr-TR', { minimumFractionDigits: 1, maximumFractionDigits: 1 })}`;
}
