import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AuthService } from '../core/auth.service';
import type { Conto, ContoRichiesta, SaldiConti } from '../core/modelli';
import { ArchivioUtenteService, INDEXED_DB } from '../core/offline/archivio-locale';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';

import { ContiService } from './conti.service';

const BASE = 'http://api/api/v1/abitazioni/7/conti';

const conto = (id: number, nome: string): Conto => ({
  id,
  nome,
  istituto: null,
  intestatari: [{ utenteId: 1, nome: 'Mario' }],
  saldoIniziale: 0,
  dataSaldoIniziale: null,
  icona: null,
  ordine: 0,
  attivo: true,
  modalita: [],
});

const saldi: SaldiConti = {
  conti: [{ id: 1, nome: 'Conto BancaX', intestatari: [{ utenteId: 1, nome: 'Mario' }], saldo: 2550 }],
  totale: 2550,
};

describe('ContiService', () => {
  let servizio: ContiService;
  let http: HttpTestingController;
  let onLine: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { utente: signal({ uid: 'mario' }), pronto: Promise.resolve() } },
        { provide: INDEXED_DB, useValue: new IDBFactory() },
        {
          provide: AbitazioneCorrenteService,
          useValue: { abitazioneId: () => 7, urlApi: (r: string) => `http://api/api/v1/abitazioni/7/${r}` },
        },
      ],
    });
    servizio = TestBed.inject(ContiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(async () => {
    http.verify();
    onLine.mockRestore();
    await TestBed.inject(ArchivioUtenteService).eliminaDatiUtente();
  });

  it('senza opzioni elenca solo i conti attivi, con includiInattivi li chiede tutti', async () => {
    const attivi = servizio.elenco();
    const req = await vi.waitFor(() => http.expectOne((r) => r.url === BASE));
    expect(req.request.params.has('includiInattivi')).toBe(false);
    req.flush([conto(1, 'Conto BancaX')]);
    expect(await attivi).toEqual([conto(1, 'Conto BancaX')]);

    const tutti = servizio.elenco({ includiInattivi: true });
    const reqTutti = await vi.waitFor(() => http.expectOne((r) => r.url === BASE));
    expect(reqTutti.request.params.get('includiInattivi')).toBe('true');
    reqTutti.flush([]);
    await tutti;
  });

  it('legge i saldi da GET /conti/saldi', async () => {
    const risposta = servizio.saldiConOrigine();

    (await vi.waitFor(() => http.expectOne(`${BASE}/saldi`))).flush(saldi);

    expect(await risposta).toEqual({ dati: saldi, origine: 'server', salvatoIl: null });
  });

  it('crea, modifica, elimina, riordina e legge il dettaglio con le chiamate HTTP attese', async () => {
    const richiesta: ContoRichiesta = {
      nome: 'Conto famiglia',
      istituto: 'BancaX',
      intestatariUtenteIds: [1, 2],
      saldoIniziale: 1250,
      dataSaldoIniziale: '2027-01-01',
      icona: null,
    };

    const crea = servizio.crea(richiesta);
    const creaReq = http.expectOne(BASE);
    expect(creaReq.request.method).toBe('POST');
    expect(creaReq.request.body).toEqual(richiesta);
    creaReq.flush(conto(3, 'Conto famiglia'));
    await crea;

    const modifica = servizio.modifica(3, { ...richiesta, attivo: true });
    const modificaReq = http.expectOne(`${BASE}/3`);
    expect(modificaReq.request.method).toBe('PUT');
    expect(modificaReq.request.body.attivo).toBe(true);
    modificaReq.flush(conto(3, 'Conto famiglia'));
    await modifica;

    const dettaglio = servizio.dettaglio(3);
    const dettaglioReq = http.expectOne(`${BASE}/3`);
    expect(dettaglioReq.request.method).toBe('GET');
    dettaglioReq.flush(conto(3, 'Conto famiglia'));
    await dettaglio;

    const elimina = servizio.elimina(3);
    const eliminaReq = http.expectOne(`${BASE}/3`);
    expect(eliminaReq.request.method).toBe('DELETE');
    eliminaReq.flush(null, { status: 204, statusText: 'No Content' });
    await elimina;

    const riordina = servizio.riordina([{ id: 3, ordine: 0 }]);
    const riordinaReq = http.expectOne(`${BASE}/ordine`);
    expect(riordinaReq.request.method).toBe('PUT');
    expect(riordinaReq.request.body).toEqual([{ id: 3, ordine: 0 }]);
    riordinaReq.flush(null);
    await riordina;
  });

  it('Consultazione dei conti senza rete: elenco e saldi dell’ultimo aggiornamento, con la data', async () => {
    const elenco = servizio.elencoConOrigine({ includiInattivi: true });
    (await vi.waitFor(() => http.expectOne((r) => r.url === BASE))).flush([conto(1, 'Conto BancaX')]);
    await elenco;
    const online = servizio.saldiConOrigine();
    (await vi.waitFor(() => http.expectOne(`${BASE}/saldi`))).flush(saldi);
    await online;

    onLine.mockReturnValue(false);

    const elencoOffline = await servizio.elencoConOrigine({ includiInattivi: true });
    const saldiOffline = await servizio.saldiConOrigine();
    expect(elencoOffline.origine).toBe('cache');
    expect(elencoOffline.dati).toEqual([conto(1, 'Conto BancaX')]);
    expect(elencoOffline.salvatoIl).not.toBeNull();
    expect(saldiOffline.origine).toBe('cache');
    expect(saldiOffline.dati).toEqual(saldi);
  });

  it('Conti mai scaricati: offline segnala che i dati non sono disponibili', async () => {
    onLine.mockReturnValue(false);

    await expect(servizio.saldiConOrigine()).rejects.toBeInstanceOf(DatiNonDisponibiliOffline);
    await expect(servizio.elencoConOrigine()).rejects.toBeInstanceOf(DatiNonDisponibiliOffline);
  });
});
