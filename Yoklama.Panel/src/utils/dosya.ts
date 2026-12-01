/**
 * Dosya indirme yardımcıları (K4 rapor ekranları).
 */

/**
 * Content-Disposition başlığından dosya adını çıkarır.
 * Önce RFC 5987 `filename*=UTF-8''...` (Türkçe karakterler tam gelir), yoksa `filename=...` okunur.
 * Örnek (K2): `attachment; filename=BLM301_yoklama_2026-12-01.xlsx; filename*=UTF-8''BLM301_yoklama_2026-12-01.xlsx`
 */
export function dosyaAdiCoz(contentDisposition: string | null): string | null {
  if (!contentDisposition) return null;

  // filename*=karakterseti'dil'yüzde-kodlu-değer
  const genisletilmis = /(?:^|;)\s*filename\*\s*=\s*"?([^';"]*)'[^']*'([^;"]*)"?/i.exec(contentDisposition);
  if (genisletilmis) {
    const karakterSeti = genisletilmis[1].trim().toLowerCase();
    const kodlu = genisletilmis[2].trim();
    let cozulmus: string | null = null;
    if (karakterSeti === 'utf-8' || karakterSeti === '') {
      cozulmus = yuzdeKodunuCoz(kodlu);
    } else if (karakterSeti === 'iso-8859-1') {
      cozulmus = kodlu.replace(/%([0-9a-f]{2})/gi, (_, hex: string) =>
        String.fromCharCode(parseInt(hex, 16))
      );
    }
    if (cozulmus && cozulmus.trim()) return cozulmus.trim();
  }

  // filename="..." (tırnaklı, \" kaçışlı) ya da filename=... (tırnaksız)
  const duz = /(?:^|;)\s*filename\s*=\s*(?:"((?:[^"\\]|\\.)*)"|([^;]*))/i.exec(contentDisposition);
  if (duz) {
    const ham = duz[1] !== undefined ? duz[1].replace(/\\(.)/g, '$1') : (duz[2] ?? '');
    const temiz = ham.trim();
    if (temiz) return yuzdeKodunuCoz(temiz) ?? temiz;
  }

  return null;
}

/** URL (yüzde) kodlamasını çözer; geçersiz kodlamada null döner. */
function yuzdeKodunuCoz(metin: string): string | null {
  try {
    return decodeURIComponent(metin);
  } catch {
    return null;
  }
}

/**
 * Blob'u tarayıcıda dosya olarak indirir (geçici <a download> ile).
 * Object URL hemen değil biraz sonra bırakılır: bazı tarayıcılar (Safari, Firefox) indirmeyi
 * click()'ten sonra eşzamansız başlatır ve URL erken bırakılırsa indirme iptal olur.
 */
export function blobIndir(blob: Blob, dosyaAdi: string): void {
  const url = URL.createObjectURL(blob);
  const baglanti = document.createElement('a');
  baglanti.href = url;
  baglanti.download = dosyaAdi;
  baglanti.style.display = 'none';
  document.body.appendChild(baglanti);
  baglanti.click();
  baglanti.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

const istanbulTarihBicimleyici = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'Europe/Istanbul',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
});

/** Europe/Istanbul'a göre bugünün tarihi, yyyy-MM-dd. */
function istanbulBugun(tarih: Date = new Date()): string {
  const parcalar = istanbulTarihBicimleyici.formatToParts(tarih);
  const al = (tur: Intl.DateTimeFormatPartTypes) => parcalar.find((p) => p.type === tur)?.value ?? '';
  return `${al('year')}-${al('month')}-${al('day')}`;
}

/**
 * Sunucu dosya adı vermediğinde (ya da başlık okunamadığında) kullanılan ad:
 * `{DersKodu}_yoklama_{yyyy-MM-dd}.{uzanti}`, tarih Türkiye saatine göre bugün.
 *
 * Ders kodu ExcelServisi.DosyaAdi ile aynı kuralla temizlenir: dosya adında geçersiz karakterler ve
 * boşluklar '-' olur. .NET'in Path.GetInvalidFileNameChars() listesi sunucunun işletim sistemine göre
 * değişir (Linux'ta yalnızca '/' ve NUL); burada Windows listesi (üst küme) kullanılır, çünkü dosya
 * kullanıcının bilgisayarına kaydedilir.
 */
export function yedekRaporDosyaAdi(dersKod: string, uzanti: 'xlsx' | 'csv'): string {
  const kod = dersKod.replace(/[<>:"/\\|?*\u0000-\u001f\s\u0085]/g, '-');
  return `${kod}_yoklama_${istanbulBugun()}.${uzanti}`;
}
