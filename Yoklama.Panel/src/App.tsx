import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom';
import { UstMenu } from './components/UstMenu';
import { AuthSaglayici, useAuth } from './context/AuthContext';
import { CanliOturumSayfasi } from './pages/CanliOturumSayfasi';
import { DerslerSayfasi } from './pages/DerslerSayfasi';
import { GecmisOturumlarSayfasi } from './pages/GecmisOturumlarSayfasi';
import { GirisSayfasi } from './pages/GirisSayfasi';
import { OgrenciRaporSayfasi } from './pages/OgrenciRaporSayfasi';
import { OturumDetaySayfasi } from './pages/OturumDetaySayfasi';
import { RaporlarSayfasi } from './pages/RaporlarSayfasi';

function KorumaliYerlesim() {
  const { girisYapildiMi } = useAuth();
  if (!girisYapildiMi) {
    return <Navigate to="/giris" replace />;
  }

  return (
    <div className="uygulama-iskeleti">
      <UstMenu />
      <main className="ana-icerik">
        <Outlet />
      </main>
    </div>
  );
}

export function App() {
  return (
    <AuthSaglayici>
      <BrowserRouter>
        <Routes>
          <Route path="/giris" element={<GirisSayfasi />} />

          <Route element={<KorumaliYerlesim />}>
            <Route path="/dersler" element={<DerslerSayfasi />} />
            <Route path="/oturumlar" element={<GecmisOturumlarSayfasi />} />
            <Route path="/oturumlar/:id/canli" element={<CanliOturumSayfasi />} />
            <Route path="/oturumlar/:id" element={<OturumDetaySayfasi />} />
            {/* K4: raporlar */}
            <Route path="/raporlar" element={<RaporlarSayfasi />} />
            <Route path="/raporlar/ders/:dersId/ogrenci/:ogrenciId" element={<OgrenciRaporSayfasi />} />
          </Route>

          <Route path="*" element={<Navigate to="/dersler" replace />} />
        </Routes>
      </BrowserRouter>
    </AuthSaglayici>
  );
}

export default App;
