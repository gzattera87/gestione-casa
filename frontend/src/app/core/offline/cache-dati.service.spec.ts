import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { NEVER, of, throwError } from 'rxjs';
import { vi } from 'vitest';

import { AuthService } from '../auth.service';

import type { ArchivioLocale } from './archivio-locale';
import { ArchivioUtenteService, INDEXED_DB, STORE_CACHE } from './archivio-locale';
import { CacheDatiService, DatiNonDisponibiliOffline, TIMEOUT_LETTURA_MS } from './cache-dati.service';
import { ConnettivitaService } from './connettivita.service';

const reteAssente = () => throwError(() => new HttpErrorResponse({ status: 0 }));

describe('CacheDatiService', () => {
  let cache: CacheDatiService;
  let onLine: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { utente: signal({ uid: 'mario' }), pronto: Promise.resolve() } },
        { provide: INDEXED_DB, useValue: new IDBFactory() },
      ],
    });
    cache = TestBed.inject(CacheDatiService);
  });

  afterEach(async () => {
    vi.useRealTimers();
    onLine.mockRestore();
    await TestBed.inject(ArchivioUtenteService).eliminaDatiUtente();
  });

  it('online legge dal server e salva la risposta', async () => {
    const letto = await cache.leggi('12:categorie', () => of(['Spesa']));

    expect(letto).toEqual({ dati: ['Spesa'], origine: 'server', salvatoIl: null });
  });

  it('Apertura senza rete: restituisce i dati salvati con la data', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2027-01-08T10:37:00Z'));
    await cache.leggi('12:movimenti:2027-01', () => of({ movimenti: [1] }));
    vi.setSystemTime(new Date('2027-01-09T08:00:00Z'));
    onLine.mockReturnValue(false);
    const server = vi.fn(() => of({ movimenti: [] }));

    const letto = await cache.leggi('12:movimenti:2027-01', server);

    expect(server).not.toHaveBeenCalled();
    expect(letto).toEqual({ dati: { movimenti: [1] }, origine: 'cache', salvatoIl: '2027-01-08T10:37:00.000Z' });
  });

  it('su errore di rete usa la cache e segna offline', async () => {
    await cache.leggi('12:categorie', () => of(['Spesa']));

    const letto = await cache.leggi('12:categorie', reteAssente);

    expect(letto.origine).toBe('cache');
    expect(letto.dati).toEqual(['Spesa']);
  });

  it('oltre il timeout usa la cache', async () => {
    await cache.leggi('12:categorie', () => of(['Spesa']));
    vi.useFakeTimers({ shouldAdvanceTime: true });

    const lettura = cache.leggi('12:categorie', () => NEVER);
    await vi.advanceTimersByTimeAsync(TIMEOUT_LETTURA_MS);

    expect((await lettura).origine).toBe('cache');
    expect(TestBed.inject(ConnettivitaService).online()).toBe(false);
  });

  it('Mese mai consultato: errore dedicato invece di un elenco vuoto', async () => {
    onLine.mockReturnValue(false);

    await expect(cache.leggi('12:movimenti:2026-03', () => of({}))).rejects.toBeInstanceOf(DatiNonDisponibiliOffline);
    await expect(cache.leggi('12:movimenti:2026-03', () => of({}))).rejects.toThrow('Dati non disponibili offline');
  });

  it('gli errori del server non usano la cache', async () => {
    await cache.leggi('12:categorie', () => of(['Spesa']));
    const errore = new HttpErrorResponse({ status: 404 });

    await expect(cache.leggi('12:categorie', () => throwError(() => errore))).rejects.toBe(errore);
  });

  it('separa le abitazioni e applica daCache ai soli dati salvati', async () => {
    await cache.leggi('12:movimenti:2027-01', () => of([1, 2, 3]));
    onLine.mockReturnValue(false);

    const filtrato = await cache.leggi('12:movimenti:2027-01', () => of([]), { daCache: (d) => d.slice(0, 1) });

    expect(filtrato.dati).toEqual([1]);
    await expect(cache.leggi('20:movimenti:2027-01', () => of([]))).rejects.toBeInstanceOf(DatiNonDisponibiliOffline);
  });

  it('con salva: false non scrive la risposta', async () => {
    await cache.leggi('12:movimenti:2027-01', () => of(['filtrati']), { salva: false });
    onLine.mockReturnValue(false);

    await expect(cache.leggi('12:movimenti:2027-01', () => of([]))).rejects.toBeInstanceOf(DatiNonDisponibiliOffline);
  });

  it('conserva solo le voci più recenti del prefisso', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    const conserva = { prefisso: '12:movimenti:', numero: 2 };
    for (const [i, mese] of ['2027-01', '2027-02', '2027-03'].entries()) {
      vi.setSystemTime(new Date(2027, 0, 1, 10, i));
      await cache.leggi(`12:movimenti:${mese}`, () => of(mese), { conserva });
    }
    await cache.leggi('12:categorie', () => of([]), { conserva });

    const archivio = (await TestBed.inject(ArchivioUtenteService).archivio()) as ArchivioLocale;
    expect((await archivio.chiavi(STORE_CACHE)).sort()).toEqual([
      '12:categorie',
      '12:movimenti:2027-02',
      '12:movimenti:2027-03',
    ]);
  });
});
