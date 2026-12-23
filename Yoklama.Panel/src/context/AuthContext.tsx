import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import {
  kayitliAuthGetir,
  kayitliAuthKaydet,
  oturumBittiDinle,
  panelServisi,
  varsayilanVeriKaynagiGetir,
  type VeriKaynagiModu,
} from '../api/istemci';
import type { KullaniciRolu, Ogretmen } from '../api/swagger-types';

interface AuthBaglamiDegeri {
  ogretmen: Ogretmen | null;
  token: string | null;
  rol: KullaniciRolu;
  /** Token sunucuda geçersiz olduğu için çıkış yapıldıysa true (giriş sayfası açıklama gösterir). */
  oturumSuresiDoldu: boolean;
  veriKaynagi: VeriKaynagiModu;
  girisYapildiMi: boolean;
  girisYap: (eposta: string, sifre: string, mod: VeriKaynagiModu) => Promise<void>;
  cikisYap: () => void;
}

const AuthContext = createContext<AuthBaglamiDegeri | undefined>(undefined);

export function AuthSaglayici({ children }: { children: React.ReactNode }) {
  const baslangic = useMemo(() => kayitliAuthGetir(), []);

  const [ogretmen, setOgretmen] = useState<Ogretmen | null>(baslangic?.ogretmen ?? null);
  const [token, setToken] = useState<string | null>(baslangic?.token ?? null);
  const [rol, setRol] = useState<KullaniciRolu>(baslangic?.rol ?? 'ogretmen');
  const [oturumSuresiDoldu, setOturumSuresiDoldu] = useState(false);
  const [veriKaynagi, setVeriKaynagi] = useState<VeriKaynagiModu>(
    baslangic?.veriKaynagi ?? varsayilanVeriKaynagiGetir()
  );

  const girisYap = useCallback(async (eposta: string, sifre: string, mod: VeriKaynagiModu) => {
    const yanit = await panelServisi.girisYap({ eposta, sifre }, mod);
    setOgretmen(yanit.ogretmen);
    setToken(yanit.token);
    setRol(yanit.rol);
    setOturumSuresiDoldu(false);
    setVeriKaynagi(mod);
    kayitliAuthKaydet({
      token: yanit.token,
      ogretmen: yanit.ogretmen,
      veriKaynagi: mod,
      rol: yanit.rol,
    });
  }, []);

  const cikisYap = useCallback(() => {
    setOgretmen(null);
    setToken(null);
    setRol('ogretmen');
    setOturumSuresiDoldu(false);
    kayitliAuthKaydet(null);
  }, []);

  useEffect(
    () =>
      oturumBittiDinle((gecersizToken) => {
        // Yeniden girişten önce gönderilmiş bir isteğin geç yanıtı yeni oturumu kapatmasın
        if (gecersizToken !== token) return;
        cikisYap();
        setOturumSuresiDoldu(true);
      }),
    [token, cikisYap]
  );

  const deger = useMemo<AuthBaglamiDegeri>(
    () => ({
      ogretmen,
      token,
      rol,
      oturumSuresiDoldu,
      veriKaynagi,
      girisYapildiMi: Boolean(ogretmen && token),
      girisYap,
      cikisYap,
    }),
    [ogretmen, token, rol, oturumSuresiDoldu, veriKaynagi, girisYap, cikisYap]
  );

  return <AuthContext.Provider value={deger}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthBaglamiDegeri {
  const baglam = useContext(AuthContext);
  if (!baglam) {
    throw new Error('useAuth yalnızca AuthSaglayici içinde kullanılabilir.');
  }
  return baglam;
}
