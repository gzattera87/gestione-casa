import { vi } from 'vitest';

import { AuthService } from './auth.service';
import { NotificheService } from './notifiche.service';

// autenticazione — Logout e notifiche. Firebase Auth non si inizializza sotto jsdom: si esegue il
// metodo esci() vero su un contesto minimo (injector e signOut simulati).
describe('AuthService: logout e notifiche', () => {
  let ordine: string[];
  let rimuoviPerLogout: ReturnType<typeof vi.fn>;

  function esci(): Promise<void> {
    const contesto = {
      injector: { get: (token: unknown) => (token === NotificheService ? { rimuoviPerLogout } : null) },
      chiudiSessione: async () => void ordine.push('signOut'),
    };
    return AuthService.prototype.esci.call(contesto as unknown as AuthService);
  }

  beforeEach(() => {
    ordine = [];
    rimuoviPerLogout = vi.fn(async () => void ordine.push('rimozione dispositivo'));
  });

  it('rimuove il dispositivo dalle notifiche prima di chiudere la sessione', async () => {
    await esci();

    expect(ordine).toEqual(['rimozione dispositivo', 'signOut']);
  });

  it('logout senza connessione: la sessione si chiude comunque', async () => {
    rimuoviPerLogout.mockRejectedValue(new Error('rete'));

    await esci();

    expect(ordine).toEqual(['signOut']);
  });
});
