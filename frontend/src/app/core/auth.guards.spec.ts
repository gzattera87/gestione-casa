import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { type ActivatedRouteSnapshot, type RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';

import { authGuard, loginGuard } from './auth.guards';
import { AuthService } from './auth.service';
import { SbloccoBiometricoService } from './sblocco-biometrico.service';

describe('guard di autenticazione', () => {
  const autenticato = signal(false);
  let attendiSblocco: () => Promise<boolean>;

  beforeEach(() => {
    attendiSblocco = () => Promise.resolve(true);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { pronto: Promise.resolve(), autenticato } },
        { provide: SbloccoBiometricoService, useValue: { attendiSblocco: () => attendiSblocco() } },
      ],
    });
  });

  function esegui(guard: typeof authGuard): Promise<unknown> {
    return TestBed.runInInjectionContext(
      () => guard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot) as Promise<unknown>,
    );
  }

  it('authGuard senza sessione rimanda al login', async () => {
    autenticato.set(false);
    const esito = await esegui(authGuard);
    expect(esito).toBeInstanceOf(UrlTree);
    expect(String(esito)).toBe('/login');
  });

  it('authGuard con sessione e senza sblocco attivo lascia passare', async () => {
    autenticato.set(true);
    expect(await esegui(authGuard)).toBe(true);
  });

  it('authGuard con sblocco attivo attende lo sblocco', async () => {
    autenticato.set(true);
    let sblocca!: (v: boolean) => void;
    attendiSblocco = () => new Promise((resolve) => (sblocca = resolve));

    let esito: unknown = 'in attesa';
    const guardia = esegui(authGuard).then((v) => (esito = v));
    await new Promise((r) => setTimeout(r));
    expect(esito).toBe('in attesa');

    sblocca(true);
    await guardia;
    expect(esito).toBe(true);
  });

  it('authGuard se l utente esce dalla schermata di sblocco rimanda al login', async () => {
    autenticato.set(true);
    attendiSblocco = () => Promise.resolve(false);
    expect(String(await esegui(authGuard))).toBe('/login');
  });

  it('loginGuard con sessione rimanda alle schede', async () => {
    autenticato.set(true);
    const esito = await esegui(loginGuard);
    expect(String(esito)).toBe('/tabs');
  });

  it('loginGuard senza sessione lascia passare', async () => {
    autenticato.set(false);
    expect(await esegui(loginGuard)).toBe(true);
  });
});
