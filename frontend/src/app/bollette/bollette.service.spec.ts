import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { UtenzeService } from '../anagrafiche/utenze.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { provideCacheSoloServer } from '../core/offline/testing';

import { BolletteService } from './bollette.service';

const BASE = 'http://api/api/v1/abitazioni/7';

describe('BolletteService e UtenzeService', () => {
  let bollette: BolletteService;
  let utenze: UtenzeService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideCacheSoloServer(),
        {
          provide: AbitazioneCorrenteService,
          useValue: { abitazioneId: () => 7, urlApi: (r: string) => `${BASE}/${r}` },
        },
      ],
    });
    bollette = TestBed.inject(BolletteService);
    utenze = TestBed.inject(UtenzeService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('chiede le bollette con i soli filtri valorizzati', async () => {
    const risposta = bollette.elenco({ utenzaId: 3, anno: null, stato: undefined });

    const req = http.expectOne((r) => r.url === `${BASE}/bollette`);
    expect(req.request.params.keys()).toEqual(['utenzaId']);
    req.flush([]);
    expect(await risposta).toEqual([]);
  });

  it('paga con POST e annulla con DELETE sul pagamento', async () => {
    const paga = bollette.paga(5, { data: '2027-01-18', modalitaPagamentoId: 2 });
    const reqPaga = http.expectOne(`${BASE}/bollette/5/pagamento`);
    expect(reqPaga.request.method).toBe('POST');
    expect(reqPaga.request.body).toEqual({ data: '2027-01-18', modalitaPagamentoId: 2 });
    reqPaga.flush({ id: 5 });
    await paga;

    const annulla = bollette.annullaPagamento(5);
    const reqAnnulla = http.expectOne(`${BASE}/bollette/5/pagamento`);
    expect(reqAnnulla.request.method).toBe('DELETE');
    reqAnnulla.flush({ id: 5 });
    await annulla;
  });

  it('elenca anche le utenze disattivate su richiesta', async () => {
    const risposta = utenze.elenco({ includiInattive: true });

    const req = http.expectOne((r) => r.url === `${BASE}/utenze`);
    expect(req.request.params.get('includiInattive')).toBe('true');
    req.flush([]);
    await risposta;
  });
});
