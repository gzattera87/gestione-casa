import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { RicorrenzaRichiesta } from '../core/modelli';

import { RicorrenzeService } from './ricorrenze.service';

const BASE = 'http://api/api/v1/abitazioni/7/ricorrenze';

const AFFITTO: RicorrenzaRichiesta = {
  nome: 'Affitto',
  tipo: 'Uscita',
  importo: 750,
  categoriaId: 3,
  modalitaPagamentoId: 1,
  modalitaDestinazioneId: null,
  descrizione: null,
  frequenza: 'Mensile',
  intervallo: 1,
  dataInizio: '2027-01-05',
  dataFine: null,
  numeroOccorrenze: null,
};

describe('RicorrenzeService', () => {
  let servizio: RicorrenzeService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: AbitazioneCorrenteService,
          useValue: { abitazioneId: () => 7, urlApi: (r: string) => `http://api/api/v1/abitazioni/7/${r}` },
        },
      ],
    });
    servizio = TestBed.inject(RicorrenzeService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it("elenca le ricorrenze dell'abitazione corrente, anche sospese", async () => {
    const risposta = servizio.elenco({ includiInattive: true });

    const req = http.expectOne((r) => r.url === BASE);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('includiInattive')).toBe('true');
    req.flush([]);
    expect(await risposta).toEqual([]);
  });

  it('crea, modifica ed elimina con i metodi REST attesi', async () => {
    const crea = servizio.crea(AFFITTO);
    const creaReq = http.expectOne(BASE);
    expect(creaReq.request.method).toBe('POST');
    expect(creaReq.request.body).toEqual(AFFITTO);
    creaReq.flush({ id: 4 });
    await crea;

    const modifica = servizio.modifica(4, { ...AFFITTO, importo: 780 });
    const modificaReq = http.expectOne(`${BASE}/4`);
    expect(modificaReq.request.method).toBe('PUT');
    expect(modificaReq.request.body.importo).toBe(780);
    modificaReq.flush({ id: 4 });
    await modifica;

    const elimina = servizio.elimina(4);
    const eliminaReq = http.expectOne(`${BASE}/4`);
    expect(eliminaReq.request.method).toBe('DELETE');
    eliminaReq.flush(null, { status: 204, statusText: 'No Content' });
    expect(await elimina).toBeNull();
  });

  it('salta, sospende e riattiva con la scelta sugli arretrati', async () => {
    const salta = servizio.salta(4);
    const saltaReq = http.expectOne(`${BASE}/4/salta`);
    expect(saltaReq.request.method).toBe('POST');
    saltaReq.flush({ id: 4 });
    await salta;

    const sospendi = servizio.sospendi(4);
    http.expectOne(`${BASE}/4/sospendi`).flush({ id: 4 });
    await sospendi;

    const riattiva = servizio.riattiva(4, 'Salta');
    const riattivaReq = http.expectOne(`${BASE}/4/riattiva`);
    expect(riattivaReq.request.method).toBe('POST');
    expect(riattivaReq.request.body).toEqual({ arretrati: 'Salta' });
    riattivaReq.flush({ id: 4 });
    await riattiva;
  });

  it('chiede la generazione dei movimenti dovuti', async () => {
    const esegui = servizio.esegui();

    const req = http.expectOne(`${BASE}/esegui`);
    expect(req.request.method).toBe('POST');
    req.flush({ movimentiCreati: 2, ricorrenze: [] });
    expect((await esegui).movimentiCreati).toBe(2);
  });
});
