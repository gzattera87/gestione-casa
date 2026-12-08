import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';

import { AuthService } from '../auth.service';

import {
  ArchivioLocale,
  ArchivioUtenteService,
  INDEXED_DB,
  STORE_CACHE,
  STORE_CODA,
  nomeDatabase,
} from './archivio-locale';

let fabbrica = new IDBFactory();
beforeEach(() => (fabbrica = new IDBFactory()));

describe('ArchivioLocale', () => {
  afterEach(async () => {
    await ArchivioLocale.elimina('mario', fabbrica);
    await ArchivioLocale.elimina('anna', fabbrica);
  });

  it('legge e scrive nella cache e nella coda', async () => {
    const archivio = await ArchivioLocale.apri('mario', fabbrica);

    await archivio.scrivi(STORE_CACHE, { dati: [1, 2], salvatoIl: '2027-01-08T10:37:00Z' }, '12:categorie');
    await archivio.scrivi(STORE_CODA, { chiaveClient: 'b', creatoIl: '2027-01-08T10:02:00Z' });
    await archivio.scrivi(STORE_CODA, { chiaveClient: 'a', creatoIl: '2027-01-08T10:01:00Z' });

    expect(await archivio.leggi(STORE_CACHE, '12:categorie')).toEqual({
      dati: [1, 2],
      salvatoIl: '2027-01-08T10:37:00Z',
    });
    expect(await archivio.leggi(STORE_CACHE, '12:modalita')).toBeUndefined();
    // La coda è in ordine di inserimento (creatoIl), non di chiave.
    expect((await archivio.tutti<{ chiaveClient: string }>(STORE_CODA)).map((o) => o.chiaveClient)).toEqual(['a', 'b']);
    await archivio.cancella(STORE_CODA, 'a');
    expect(await archivio.chiavi(STORE_CODA)).toEqual(['b']);
    archivio.chiudi();
  });

  it('separa i dati per utente', async () => {
    const mario = await ArchivioLocale.apri('mario', fabbrica);
    await mario.scrivi(STORE_CACHE, { dati: 'di Mario', salvatoIl: '' }, '1:categorie');
    const anna = await ArchivioLocale.apri('anna', fabbrica);

    expect(await anna.leggi(STORE_CACHE, '1:categorie')).toBeUndefined();
    expect(nomeDatabase('anna')).not.toBe(nomeDatabase('mario'));
    mario.chiudi();
    anna.chiudi();
  });

  it('elimina il database dell’utente', async () => {
    const mario = await ArchivioLocale.apri('mario', fabbrica);
    await mario.scrivi(STORE_CODA, { chiaveClient: 'x', creatoIl: '' });
    mario.chiudi();

    await ArchivioLocale.elimina('mario', fabbrica);

    const riaperto = await ArchivioLocale.apri('mario', fabbrica);
    expect(await riaperto.tutti(STORE_CODA)).toEqual([]);
    riaperto.chiudi();
  });
});

describe('ArchivioUtenteService', () => {
  const utente = signal<{ uid: string } | null>({ uid: 'mario' });

  beforeEach(() => {
    utente.set({ uid: 'mario' });
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { utente, pronto: Promise.resolve() } },
        { provide: INDEXED_DB, useValue: fabbrica },
      ],
    });
  });

  afterEach(async () => {
    await ArchivioLocale.elimina('mario', fabbrica);
    await ArchivioLocale.elimina('anna', fabbrica);
  });

  it('apre il database dell’utente corrente e cambia con l’utente', async () => {
    const servizio = TestBed.inject(ArchivioUtenteService);
    await (await servizio.archivio())!.scrivi(STORE_CACHE, 'Mario', 'me');

    utente.set({ uid: 'anna' });
    TestBed.tick();

    expect(await (await servizio.archivio())!.leggi(STORE_CACHE, 'me')).toBeUndefined();
  });

  it('senza utente non apre nulla; eliminaDatiUtente cancella i dati', async () => {
    const servizio = TestBed.inject(ArchivioUtenteService);
    await (await servizio.archivio())!.scrivi(STORE_CODA, { chiaveClient: 'k', creatoIl: '' });

    await servizio.eliminaDatiUtente();
    expect(await (await servizio.archivio())!.tutti(STORE_CODA)).toEqual([]);

    utente.set(null);
    expect(await servizio.archivio()).toBeNull();
  });
});
