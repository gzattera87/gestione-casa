import { TestBed } from '@angular/core/testing';
import {
  type ActivatedRouteSnapshot,
  Router,
  type RouterStateSnapshot,
  UrlTree,
  convertToParamMap,
  provideRouter,
} from '@angular/router';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from './abitazione-corrente.service';
import { abitazioneDaNotificaGuard } from './abitazione-da-notifica.guard';

// promemoria-scadenze — Apertura dalla notifica.
describe('abitazioneDaNotificaGuard', () => {
  const servizio = {
    inizializza: vi.fn().mockResolvedValue(undefined),
    seleziona: vi.fn().mockResolvedValue(undefined),
  };

  beforeEach(() => {
    servizio.inizializza.mockClear();
    servizio.seleziona.mockClear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AbitazioneCorrenteService, useValue: servizio }],
    });
  });

  function esegui(url: string): Promise<boolean | UrlTree> {
    const albero = TestBed.inject(Router).parseUrl(url);
    const route = { queryParamMap: convertToParamMap(albero.queryParams) } as ActivatedRouteSnapshot;
    return TestBed.runInInjectionContext(
      () => abitazioneDaNotificaGuard(route, { url } as RouterStateSnapshot) as Promise<boolean | UrlTree>,
    );
  }

  it('abitazione diversa da quella corrente: la seleziona e apre Bollette senza il parametro', async () => {
    const esito = await esegui('/tabs/bollette?abitazione=20');

    expect(servizio.inizializza).toHaveBeenCalled();
    expect(servizio.seleziona).toHaveBeenCalledWith(20);
    expect(esito).toBeInstanceOf(UrlTree);
    expect(TestBed.inject(Router).serializeUrl(esito as UrlTree)).toBe('/tabs/bollette');
  });

  it('senza parametro non fa nulla', async () => {
    expect(await esegui('/tabs/bollette')).toBe(true);
    expect(servizio.seleziona).not.toHaveBeenCalled();
  });

  it('parametro non numerico: apre Bollette sull abitazione corrente', async () => {
    const esito = await esegui('/tabs/bollette?abitazione=abc');

    expect(servizio.seleziona).not.toHaveBeenCalled();
    expect(TestBed.inject(Router).serializeUrl(esito as UrlTree)).toBe('/tabs/bollette');
  });

  it('profilo non caricabile: apre comunque la pagina', async () => {
    servizio.inizializza.mockRejectedValueOnce(new Error('offline'));

    const esito = await esegui('/tabs/bollette?abitazione=20');

    expect(TestBed.inject(Router).serializeUrl(esito as UrlTree)).toBe('/tabs/bollette');
  });
});
