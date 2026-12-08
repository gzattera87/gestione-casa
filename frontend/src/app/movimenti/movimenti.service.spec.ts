import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { provideCacheSoloServer } from '../core/offline/testing';

import { MovimentiService } from './movimenti.service';

const BASE = 'http://api/api/v1/abitazioni/7/movimenti';

describe('MovimentiService', () => {
  let servizio: MovimentiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideCacheSoloServer(),
        {
          provide: AbitazioneCorrenteService,
          useValue: { abitazioneId: () => 7, urlApi: (r: string) => `http://api/api/v1/abitazioni/7/${r}` },
        },
      ],
    });
    servizio = TestBed.inject(MovimentiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('chiede il mese con i soli filtri valorizzati', async () => {
    const risposta = servizio.mese(2027, 1, { tipo: 'Uscita', categoriaId: null, modalitaId: 4, testo: '' });

    const req = http.expectOne((r) => r.url === BASE);
    expect(req.request.params.keys().sort()).toEqual(['anno', 'mese', 'modalitaId', 'tipo']);
    expect(req.request.params.get('mese')).toBe('1');
    expect(req.request.params.get('modalitaId')).toBe('4');
    req.flush({ anno: 2027, mese: 1, movimenti: [], totaleEntrate: 0, totaleUscite: 0, saldo: 0 });
    expect((await risposta).anno).toBe(2027);
  });

  it('elimina con DELETE sul movimento', async () => {
    const elimina = servizio.elimina(12);

    const req = http.expectOne(`${BASE}/12`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
    await elimina;
  });
});
