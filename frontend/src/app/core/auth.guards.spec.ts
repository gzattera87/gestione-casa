import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { type ActivatedRouteSnapshot, type RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';

import { authGuard, loginGuard } from './auth.guards';
import { AuthService } from './auth.service';

describe('guard di autenticazione', () => {
  const autenticato = signal(false);

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { pronto: Promise.resolve(), autenticato } }],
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

  it('authGuard con sessione lascia passare', async () => {
    autenticato.set(true);
    expect(await esegui(authGuard)).toBe(true);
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
