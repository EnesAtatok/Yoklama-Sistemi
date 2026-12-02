// Baş harfli yuvarlak avatar. Renk öğrenci numarasından seçilir; kamera uygulamasındaki
// "Son gelenler" listesiyle (WindowsFormsApp56/Arayuz/Bilesenler.cs) aynı palet ve aynı hesap,
// böylece bir öğrenci iki ekranda da aynı renkte görünür.

const PALETLER: ReadonlyArray<readonly [string, string]> = [
  ['#dbeafe', '#1e40af'],
  ['#f3e8ff', '#6b21a8'],
  ['#fef3c7', '#92400e'],
  ['#dcfce7', '#166534'],
  ['#fce7f3', '#9d174d'],
  ['#ccfbf1', '#115e59'],
];

export function basHarfler(adSoyad: string): string {
  const parcalar = adSoyad.trim().split(/\s+/).filter(Boolean);
  if (parcalar.length === 0) return '?';
  const ilk = parcalar[0].charAt(0);
  const son = parcalar.length > 1 ? parcalar[parcalar.length - 1].charAt(0) : '';
  return (ilk + son).toLocaleUpperCase('tr-TR');
}

function paletSec(ogrenciNo: string): readonly [string, string] {
  let toplam = 0;
  for (let i = 0; i < ogrenciNo.length; i++) toplam += ogrenciNo.charCodeAt(i);
  return PALETLER[toplam % PALETLER.length];
}

interface AvatarProps {
  adSoyad: string;
  ogrenciNo: string;
  boyut?: number;
}

export function Avatar({ adSoyad, ogrenciNo, boyut = 32 }: AvatarProps) {
  const [zemin, yazi] = paletSec(ogrenciNo);
  return (
    <span
      className="avatar"
      aria-hidden="true"
      style={{
        width: boyut,
        height: boyut,
        background: zemin,
        color: yazi,
        fontSize: Math.round(boyut * 0.38),
      }}
    >
      {basHarfler(adSoyad)}
    </span>
  );
}
