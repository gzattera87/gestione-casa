import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AuthService } from '../core/auth.service';
import type { Fornitore } from '../core/modelli';
import { ArchivioUtenteService, INDEXED_DB } from '../core/offline/archivio-locale';

import { FornitoriService } from './fornitori.service';

const BASE = 'http://api/api/v1/abitazioni/7/fornitori';

const fornitore = (id: number, nome: string, attiva = true): Fornitore => ({ id, nome, note: null, attiva });

describe('FornitoriService', () => {
  let servizio: FornitoriService;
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
    servizio = TestBed.inject(FornitoriService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(async () => {
    http.verify();
    onLine.mockRestore();
    await TestBed.inject(ArchivioUtenteService).eliminaDatiUtente();
  });

  /** Elenco online: risponde il server con l'elenco completo. */
  async function scaricaElenco(elenco: Fornitore[], includiInattive = false): Promise<Fornitore[]> {
    const risposta = servizio.elenco({ includiInattive });
    const req = await vi.waitFor(() => http.expectOne((r) => r.url === BASE));
    expect(req.request.params.get('includiInattive')).toBe('true');
    req.flush(elenco);
    return risposta;
  }

  it("scarica l'elenco completo e senza opzioni restituisce solo gli attivi", async () => {
    const elenco = [fornitore(1, 'Esselunga'), fornitore(2, 'Lidl', false)];

    expect(await scaricaElenco(elenco)).toEqual([elenco[0]]);
    expect(await scaricaElenco(elenco, true)).toEqual(elenco);
  });

  it("Fornitori offline: restituisce l'ultimo elenco scaricato", async () => {
    await scaricaElenco([fornitore(1, 'Esselunga'), fornitore(2, 'Lidl', false)]);
    onLine.mockReturnValue(false);

    expect(await servizio.elenco({ includiInattive: true })).toEqual([
      fornitore(1, 'Esselunga'),
      fornitore(2, 'Lidl', false),
    ]);
    expect(await servizio.elenco()).toEqual([fornitore(1, 'Esselunga')]);
  });

  it("dopo creazione, modifica ed eliminazione l'elenco salvato segue le risposte del server", async () => {
    await scaricaElenco([fornitore(1, 'Esselunga'), fornitore(2, 'Lidl')]);

    const crea = servizio.crea({ nome: 'Coop', note: null });
    const creaReq = await vi.waitFor(() => http.expectOne(BASE));
    expect(creaReq.request.method).toBe('POST');
    expect(creaReq.request.body).toEqual({ nome: 'Coop', note: null });
    creaReq.flush(fornitore(3, 'Coop'));
    await crea;

    const modifica = servizio.modifica(1, { nome: 'Esselunga Viale Monza', note: 'sotto casa' });
    const modificaReq = await vi.waitFor(() => http.expectOne(`${BASE}/1`));
    expect(modificaReq.request.method).toBe('PUT');
    modificaReq.flush({ ...fornitore(1, 'Esselunga Viale Monza'), note: 'sotto casa' });
    await modifica;

    // Lidl è usato: il server lo disattiva e lo restituisce.
    const disattiva = servizio.elimina(2);
    const disattivaReq = await vi.waitFor(() => http.expectOne(`${BASE}/2`));
    expect(disattivaReq.request.method).toBe('DELETE');
    disattivaReq.flush(fornitore(2, 'Lidl', false));
    expect(await disattiva).toEqual(fornitore(2, 'Lidl', false));

    // Coop non è mai stato usato: cancellato (204).
    const cancella = servizio.elimina(3);
    (await vi.waitFor(() => http.expectOne(`${BASE}/3`))).flush(null, { status: 204, statusText: 'No Content' });
    expect(await cancella).toBeNull();

    onLine.mockReturnValue(false);
    expect(await servizio.elenco({ includiInattive: true })).toEqual([
      { ...fornitore(1, 'Esselunga Viale Monza'), note: 'sotto casa' },
      fornitore(2, 'Lidl', false),
    ]);
  });
});
