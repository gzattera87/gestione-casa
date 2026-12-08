import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { provideCacheSoloServer } from '../core/offline/testing';

import { CategorieService } from './categorie.service';

const BASE = 'http://api/api/v1/abitazioni/7/categorie';

describe('CategorieService', () => {
  let servizio: CategorieService;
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
    servizio = TestBed.inject(CategorieService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it("elenca le categorie dell'abitazione corrente con i filtri", async () => {
    const risposta = servizio.elenco({ tipo: 'Entrata', includiInattive: true });

    const req = http.expectOne((r) => r.url === BASE);
    expect(req.request.params.get('tipo')).toBe('Entrata');
    expect(req.request.params.get('includiInattive')).toBe('true');
    req.flush([]);
    expect(await risposta).toEqual([]);
  });

  it('crea, modifica ed elimina con i metodi REST attesi', async () => {
    const richiesta = { nome: 'Animali', tipo: 'Uscita' as const, icona: 'paw', colore: null };

    const crea = servizio.crea(richiesta);
    const creaReq = http.expectOne(BASE);
    expect(creaReq.request.method).toBe('POST');
    expect(creaReq.request.body).toEqual(richiesta);
    creaReq.flush({ id: 3 });
    await crea;

    const modifica = servizio.modifica(3, richiesta);
    const modificaReq = http.expectOne(`${BASE}/3`);
    expect(modificaReq.request.method).toBe('PUT');
    modificaReq.flush({ id: 3 });
    await modifica;

    const elimina = servizio.elimina(3);
    const eliminaReq = http.expectOne(`${BASE}/3`);
    expect(eliminaReq.request.method).toBe('DELETE');
    eliminaReq.flush(null);
    await elimina;
  });

  it('invia modalità abituale e soglie nel body', async () => {
    const richiesta = {
      nome: 'Spesa alimentare',
      tipo: 'Uscita' as const,
      icona: 'cart',
      colore: null,
      modalitaPagamentoId: 4,
      soglie: [
        { id: 10, periodo: 'Mensile' as const, importo: 300, percentualeAvviso: 80 },
        { periodo: 'Annuale' as const, importo: 3000, percentualeAvviso: 90 },
      ],
    };

    const modifica = servizio.modifica(3, richiesta);
    const req = http.expectOne(`${BASE}/3`);
    expect(req.request.body.modalitaPagamentoId).toBe(4);
    expect(req.request.body.soglie).toEqual(richiesta.soglie);
    req.flush({ id: 3 });
    await modifica;
  });

  it('invia il nuovo ordine', async () => {
    const riordina = servizio.riordina([{ id: 2, ordine: 0 }]);

    const req = http.expectOne(`${BASE}/ordine`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual([{ id: 2, ordine: 0 }]);
    req.flush(null);
    await riordina;
  });
});
