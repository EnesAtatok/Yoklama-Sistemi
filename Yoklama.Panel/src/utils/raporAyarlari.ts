/**
 * Devamsızlık sınırı ayarları (K4).
 *
 * API'de devamsızlık sınırı kavramı yoktur; K2 yalnızca sayıları verir. Buradaki sınır panel tarafında
 * gösterilen bir uyarıdır, kimsenin notunu ya da durumunu değiştirmez. Sınır değişirse yalnızca bu dosya değişir.
 */
import type { DersRaporOgrenci } from '../api/raporTipleri';

/** Devamsızlık oranı bu yüzdeyi AŞARSA öğrenci "Sınırı aştı" olarak işaretlenir. */
export const DEVAMSIZLIK_SINIRI_YUZDE = 30;

/** Devamsızlık oranı bu yüzdeye ULAŞIRSA (ve sınırı aşmadıysa) öğrenci "Sınıra yakın" olarak işaretlenir. */
export const SINIRA_YAKIN_YUZDE = 20;

export type DevamsizlikDurumu = 'normal' | 'yakin' | 'asti';

/** Devamsızlık oranı = devamsizlikSayisi / toplamOturum * 100. Kapalı oturum yoksa 'normal'. */
export function devamsizlikDurumu(
  ogrenci: Pick<DersRaporOgrenci, 'devamsizlikSayisi'>,
  toplamOturum: number
): DevamsizlikDurumu {
  if (toplamOturum <= 0) return 'normal';
  const oran = (ogrenci.devamsizlikSayisi / toplamOturum) * 100;
  if (oran > DEVAMSIZLIK_SINIRI_YUZDE) return 'asti';
  if (oran >= SINIRA_YAKIN_YUZDE) return 'yakin';
  return 'normal';
}
