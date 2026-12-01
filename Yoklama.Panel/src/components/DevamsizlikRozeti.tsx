import type { DevamsizlikDurumu } from '../utils/raporAyarlari';

interface DevamsizlikRozetiProps {
  durum: DevamsizlikDurumu;
  /** 'normal' durumda da rozet gösterilsin mi (tabloda boş kalır, özet kartında "Normal" yazar). */
  normalGoster?: boolean;
}

/** Devamsızlık sınırı rozeti (K4). Sınır kuralı utils/raporAyarlari.ts'dedir. */
export function DevamsizlikRozeti({ durum, normalGoster = false }: DevamsizlikRozetiProps) {
  if (durum === 'asti') return <span className="rozet rozet-kirmizi">Sınırı aştı</span>;
  if (durum === 'yakin') return <span className="rozet rozet-uyari">Sınıra yakın</span>;
  return normalGoster ? <span className="rozet rozet-yesil">Normal</span> : null;
}
