import React, { createContext, useCallback, useContext, useMemo, useState } from 'react';
import {
  kayitliAuthGetir,
  kayitliAuthKaydet,
  panelServisi,
  varsayilanVeriKaynagiGetir,
  type VeriKaynagiModu,
} from '../api/istemci';
import type { Ogretmen } from '../api/swagger-types';

interface AuthBaglamiDegeri {
  ogretmen: Ogretmen | null;
  token: string | null;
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
  const [veriKaynagi, setVeriKaynagi] = useState<VeriKaynagiModu>(
    baslangic?.veriKaynagi ?? varsayilanVeriKaynagiGetir()
  );

  const girisYap = useCallback(async (eposta: string, sifre: string, mod: VeriKaynagiModu) => {
    const yanit = await panelServisi.girisYap({ eposta, sifre }, mod);
    setOgretmen(yanit.ogretmen);
    setToken(yanit.token);
    setVeriKaynagi(mod);
    kayitliAuthKaydet({
      token: yanit.token,
      ogretmen: yanit.ogretmen,
      veriKaynagi: mod,
    });
  }, []);

  const cikisYap = useCallback(() => {
    setOgretmen(null);
    setToken(null);
    kayitliAuthKaydet(null);
  }, []);

  const deger = useMemo<AuthBaglamiDegeri>(
    () => ({
      ogretmen,
      token,
      veriKaynagi,
      girisYapildiMi: Boolean(ogretmen && token),
      girisYap,
      cikisYap,
    }),
    [ogretmen, token, veriKaynagi, girisYap, cikisYap]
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
