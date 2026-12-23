import { NavLink, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

export function UstMenu() {
  const { ogretmen, rol, veriKaynagi, cikisYap } = useAuth();
  const navigate = useNavigate();

  const cikisIsle = () => {
    cikisYap();
    navigate('/giris', { replace: true });
  };

  return (
    <header className="ust-menu">
      <div className="ust-menu-ic">
        <div className="marka-blok">
          <div className="marka-ikon" aria-hidden="true">
            YS
          </div>
          <div>
            <div className="marka-baslik">Yoklama Sistemi</div>
            <div className="marka-alt">{rol === 'mudur' ? 'Müdür Paneli' : 'Öğretmen Paneli'}</div>
          </div>
        </div>

        <nav className="gezinme-baglantilari" aria-label="Ana menü">
          {rol === 'mudur' ? (
            <NavLink
              to="/mudur"
              className={({ isActive }) => `gezinme-link ${isActive ? 'aktif' : ''}`}
            >
              Ders Atama
            </NavLink>
          ) : (
            <>
              <NavLink
                to="/dersler"
                className={({ isActive }) => `gezinme-link ${isActive ? 'aktif' : ''}`}
              >
                Derslerim
              </NavLink>
              <NavLink
                to="/oturumlar"
                end
                className={({ isActive }) => `gezinme-link ${isActive ? 'aktif' : ''}`}
              >
                Geçmiş Oturumlar
              </NavLink>
              <NavLink
                to="/raporlar"
                className={({ isActive }) => `gezinme-link ${isActive ? 'aktif' : ''}`}
              >
                Raporlar
              </NavLink>
            </>
          )}
        </nav>

        <div className="kullanici-blok">
          <span
            className={`veri-etiketi ${veriKaynagi === 'api' ? 'veri-api' : 'veri-mock'}`}
            title={
              veriKaynagi === 'api'
                ? 'K2 ASP.NET Core Web API ve SignalR sunucusuna bağlı'
                : 'docs/test-verisi/ornek-veri.json sahte verisiyle çalışıyor'
            }
          >
            {veriKaynagi === 'api' ? 'Canlı Sunucu (API)' : 'Sahte Veri Modu'}
          </span>

          {ogretmen && (
            <div className="ogretmen-bilgi">
              <span className="ogretmen-ad">{ogretmen.adSoyad}</span>
              <span className="ogretmen-eposta">{ogretmen.eposta}</span>
            </div>
          )}

          <button type="button" className="buton buton-ikincil buton-kucuk" onClick={cikisIsle}>
            Çıkış Yap
          </button>
        </div>
      </div>
    </header>
  );
}
