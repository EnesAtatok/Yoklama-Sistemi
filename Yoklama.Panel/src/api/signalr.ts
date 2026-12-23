import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { yoklamaAlindiOlayiEsle } from './mappers';
import type { YoklamaAlindiOlayi } from './swagger-types';

export type SignalRDurum = 'bagli' | 'baglaniyor' | 'yeniden-baglaniyor' | 'kapali' | 'hata' | 'simulasyon';

type YoklamaDinleyici = (olay: YoklamaAlindiOlayi) => void;

// Sahte veri modunda aynı sekme veya bileşenler arasında canlı olay yayını için yerel olay veriyolu
const yerelDinleyiciler = new Map<number, Set<YoklamaDinleyici>>();

export function yerelYoklamaOlayiYayinla(olay: YoklamaAlindiOlayi): void {
  const aboneSeti = yerelDinleyiciler.get(olay.oturumId);
  if (!aboneSeti) return;
  aboneSeti.forEach((dinleyici) => dinleyici(olay));
}

export interface YoklamaHubAboneligi {
  kapat: () => Promise<void>;
}

interface AbonelikSecenekleri {
  oturumId: number;
  veriKaynagi: 'mock' | 'api';
  token: string | null;
  apiBaseUrl?: string;
  onYoklamaAlindi: YoklamaDinleyici;
  /** Öğretmen "gelmedi" işaretledi (bu sekmeden, başka sekmeden ya da öğretmen programından). */
  onYoklamaGeriAlindi: (ogrenciId: number) => void;
  /**
   * Liste sunucudan yeniden alınmalı: dersin öğrencileri değişti, oturum bitti ya da bağlantı (yeniden)
   * kuruldu ve arada olay kaçmış olabilir.
   */
  onYenilemeGerekli: () => void;
  onDurumDegisti: (durum: SignalRDurum, hataMesaji?: string) => void;
}

const ABONE_OLUNAMADI = 'Oturumun canlı yayınına abone olunamadı.';

/**
 * İş Bölümü ve Akış dokümanındaki SignalR sözleşmesi:
 * - Hub adresi: `/hub/yoklama`
 * - Olaylar: `YoklamaAlindi`, `YoklamaGeriAlindi`, `OturumListesiDegisti`, `OturumBitti`
 * - Panel yalnızca açık oturumun grubuna abone olur.
 */
export function oturumCanliYayininaAboneOl(secenekler: AbonelikSecenekleri): YoklamaHubAboneligi {
  const { oturumId, veriKaynagi, token, apiBaseUrl = '', onYoklamaAlindi, onYoklamaGeriAlindi, onYenilemeGerekli, onDurumDegisti } = secenekler;

  if (veriKaynagi === 'mock') {
    if (!yerelDinleyiciler.has(oturumId)) {
      yerelDinleyiciler.set(oturumId, new Set());
    }
    yerelDinleyiciler.get(oturumId)!.add(onYoklamaAlindi);
    onDurumDegisti('simulasyon');

    return {
      kapat: async () => {
        const set = yerelDinleyiciler.get(oturumId);
        if (set) {
          set.delete(onYoklamaAlindi);
          if (set.size === 0) {
            yerelDinleyiciler.delete(oturumId);
          }
        }
      },
    };
  }

  let iptalEdildi = false;
  const temizKök = apiBaseUrl.replace(/\/+$/, '');
  const hubUrl = `${temizKök}/hub/yoklama?oturumId=${encodeURIComponent(String(oturumId))}`;

  const baglanti: HubConnection = new HubConnectionBuilder()
    .withUrl(hubUrl, {
      accessTokenFactory: () => token ?? '',
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000])
    .configureLogging(LogLevel.Warning)
    .build();

  const olayIsleyici = (hamVeri: unknown) => {
    if (iptalEdildi || !hamVeri || typeof hamVeri !== 'object') return;
    const olay = yoklamaAlindiOlayiEsle(hamVeri as Record<string, unknown>);
    if (!olay.oturumId || olay.oturumId === oturumId) {
      onYoklamaAlindi({ ...olay, oturumId });
    }
  };

  baglanti.on('YoklamaAlindi', olayIsleyici);
  baglanti.on('yoklamaAlindi', olayIsleyici);
  baglanti.on('YoklamaGeriAlindi', (hamVeri: unknown) => {
    if (iptalEdildi || !hamVeri || typeof hamVeri !== 'object') return;
    const olay = yoklamaAlindiOlayiEsle(hamVeri as Record<string, unknown>);
    if (olay.oturumId === oturumId) onYoklamaGeriAlindi(olay.ogrenciId);
  });
  const yenile = () => {
    if (!iptalEdildi) onYenilemeGerekli();
  };
  baglanti.on('OturumListesiDegisti', yenile);
  baglanti.on('OturumBitti', yenile);

  baglanti.onreconnecting(() => {
    if (!iptalEdildi) onDurumDegisti('yeniden-baglaniyor');
  });

  baglanti.onreconnected(async () => {
    if (iptalEdildi) return;
    const katildi = await oturumGrubunaKatil(baglanti, oturumId);
    if (iptalEdildi) return;
    onDurumDegisti(katildi ? 'bagli' : 'hata', katildi ? undefined : ABONE_OLUNAMADI);
    yenile();
  });

  baglanti.onclose((hata) => {
    if (iptalEdildi) return;
    onDurumDegisti(hata ? 'hata' : 'kapali', hata?.message);
  });

  onDurumDegisti('baglaniyor');

  baglanti
    .start()
    .then(async () => {
      if (iptalEdildi) {
        await baglanti.stop();
        return;
      }
      const katildi = await oturumGrubunaKatil(baglanti, oturumId);
      if (iptalEdildi) return;
      onDurumDegisti(katildi ? 'bagli' : 'hata', katildi ? undefined : ABONE_OLUNAMADI);
      yenile(); // sayfa yüklendikten sonra, abone olmadan önce gelenler
    })
    .catch((err: unknown) => {
      if (iptalEdildi) return;
      const mesaj = err instanceof Error ? err.message : 'SignalR hub bağlantısı kurulamadı.';
      onDurumDegisti('hata', mesaj);
    });

  return {
    kapat: async () => {
      iptalEdildi = true;
      baglanti.off('YoklamaAlindi', olayIsleyici);
      baglanti.off('yoklamaAlindi', olayIsleyici);
      if (baglanti.state === HubConnectionState.Connected) {
        await oturumGrubundanAyril(baglanti, oturumId);
      }
      if (baglanti.state !== HubConnectionState.Disconnected) {
        try {
          await baglanti.stop();
        } catch {
          // Kapatma sırasındaki ağ hataları yoksayılır
        }
      }
    },
  };
}

/**
 * K2 sunucusunun grup abonelik metodunun adına karşı esnek katılım:
 * Sunucu query string (`?oturumId=`) kullanıyorsa metot çağrısı sessizce geçilir,
 * açık metot bekliyorsa yaygın Türkçe/İngilizce adlar sırayla denenir. Hiçbiri olmazsa false döner;
 * o zaman olay gelmeyeceği için sayfa düzenli yenilemeye geçer.
 */
async function oturumGrubunaKatil(baglanti: HubConnection, oturumId: number): Promise<boolean> {
  const olasiMetotlar = ['OturumaAboneOl', 'OturumaKatil', 'GrubaKatil', 'JoinSession'];
  for (const metot of olasiMetotlar) {
    try {
      await baglanti.invoke(metot, oturumId);
      return true;
    } catch {
      // Sunucuda bu metot tanımlı değilse bir sonrakini dene
    }
  }
  return false;
}

async function oturumGrubundanAyril(baglanti: HubConnection, oturumId: number): Promise<void> {
  const olasiMetotlar = ['OturumdanAyril', 'AboneliktenCik', 'LeaveSession'];
  for (const metot of olasiMetotlar) {
    try {
      await baglanti.invoke(metot, oturumId);
      return;
    } catch {
      // Yoksay
    }
  }
}
