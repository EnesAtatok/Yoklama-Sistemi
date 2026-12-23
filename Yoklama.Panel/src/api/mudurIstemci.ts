import { apiIstek } from './istemci';
import type { MudurDersi, MudurOgretmeni } from './swagger-types';

/** Müdür uçları (/api/mudur). Yalnızca gerçek sunucuda vardır; sahte veri modunda müdür hesabı yoktur. */
export const mudurServisi = {
  ogretmenleriGetir: (token: string | null) =>
    apiIstek<MudurOgretmeni[]>('/api/mudur/ogretmenler', token),

  dersleriGetir: (token: string | null) => apiIstek<MudurDersi[]>('/api/mudur/dersler', token),

  dersAta: (dersId: number, ogretmenId: number, token: string | null) =>
    apiIstek<MudurDersi>(`/api/mudur/dersler/${dersId}/ogretmen`, token, {
      method: 'PUT',
      body: JSON.stringify({ ogretmenId }),
    }),

  dersOlustur: (kod: string, ad: string, ogretmenId: number, token: string | null) =>
    apiIstek<MudurDersi>('/api/mudur/dersler', token, {
      method: 'POST',
      body: JSON.stringify({ kod, ad, ogretmenId }),
    }),
};
