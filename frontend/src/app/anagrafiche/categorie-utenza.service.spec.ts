import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AuthService } from '../core/auth.service';
import type { CategoriaUtenza } from '../core/modelli';
import { ArchivioUtenteService, INDEXED_DB } from '../core/offline/archivio-locale';

import { CategorieUtenzaService } from './categorie-utenza.service';

const BASE = 'http://api/api/v1/abitazioni/7/categorie-utenza';

const categoria = (id: number, nome: string, attiva = true): CategoriaUtenza => ({ id, nome, attiva });

describe('CategorieUtenzaService', () => {
  let servizio: CategorieUtenzaService;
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
    servizio = TestBed.inject(CategorieUtenzaService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(async () => {
    http.verify();
    onLine.mockRestore();
    await TestBed.inject(ArchivioUtenteService).eliminaDatiUtente();
  });

  /** Elenco online: risponde il server con l'elenco completo. */
  async function scaricaElenco(elenco: CategoriaUtenza[], includiInattive = false): Promise<CategoriaUtenza[]> {
    const risposta = servizio.elenco({ includiInattive });
    const req = await vi.waitFor(() => http.expectOne((r) => r.url === BASE));
    expect(req.request.params.get('includiInattive')).toBe('true');
    req.flush(elenco);
    return risposta;
  }

  it("scarica l'elenco completo e senza opzioni restituisce solo gli attivi", async () => {
    const elenco = [categoria(1, 'Energia'), categoria(2, 'Servizi', false)];

    expect(await scaricaElenco(elenco)).toEqual([elenco[0]]);
    expect(await scaricaElenco(elenco, true)).toEqual(elenco);
  });

  it("Categorie utenze offline: restituisce l'ultimo elenco scaricato", async () => {
    await scaricaElenco([categoria(1, 'Energia'), categoria(2, 'Servizi', false)]);
    onLine.mockReturnValue(false);

    expect(await servizio.elenco({ includiInattive: true })).toEqual([
      categoria(1, 'Energia'),
      categoria(2, 'Servizi', false),
    ]);
    expect(await servizio.elenco()).toEqual([categoria(1, 'Energia')]);
  });

  it("dopo creazione, modifica ed eliminazione l'elenco salvato segue le risposte del server", async () => {
    await scaricaElenco([categoria(1, 'Energia'), categoria(2, 'Servizi')]);

    const crea = servizio.crea({ nome: 'Bagni' });
    const creaReq = await vi.waitFor(() => http.expectOne(BASE));
    expect(creaReq.request.method).toBe('POST');
    expect(creaReq.request.body).toEqual({ nome: 'Bagni' });
    creaReq.flush(categoria(3, 'Bagni'));
    await crea;

    const modifica = servizio.modifica(1, { nome: 'Spesa energetica' });
    const modificaReq = await vi.waitFor(() => http.expectOne(`${BASE}/1`));
    expect(modificaReq.request.method).toBe('PUT');
    modificaReq.flush(categoria(1, 'Spesa energetica'));
    await modifica;

    // Servizi è usato: il server lo disattiva e lo restituisce.
    const disattiva = servizio.elimina(2);
    const disattivaReq = await vi.waitFor(() => http.expectOne(`${BASE}/2`));
    expect(disattivaReq.request.method).toBe('DELETE');
    disattivaReq.flush(categoria(2, 'Servizi', false));
    expect(await disattiva).toEqual(categoria(2, 'Servizi', false));

    // Bagni non è mai stato usato: cancellato (204).
    const cancella = servizio.elimina(3);
    (await vi.waitFor(() => http.expectOne(`${BASE}/3`))).flush(null, { status: 204, statusText: 'No Content' });
    expect(await cancella).toBeNull();

    onLine.mockReturnValue(false);
    expect(await servizio.elenco({ includiInattive: true })).toEqual([
      categoria(2, 'Servizi', false),
      categoria(1, 'Spesa energetica'),
    ]);
  });
});
