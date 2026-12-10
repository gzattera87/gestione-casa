import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { provideCacheSoloServer } from '../core/offline/testing';

import { ModalitaPagamentoService } from './modalita-pagamento.service';

const BASE = 'http://api/api/v1/abitazioni/7/modalita-pagamento';

describe('ModalitaPagamentoService', () => {
  let servizio: ModalitaPagamentoService;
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
    servizio = TestBed.inject(ModalitaPagamentoService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('senza opzioni elenca solo le attive', async () => {
    const risposta = servizio.elenco();

    const req = http.expectOne((r) => r.url === BASE);
    expect(req.request.params.has('includiInattive')).toBe(false);
    req.flush([]);
    await risposta;
  });

  it('il saldo non è più della modalità: niente /saldi, il conto collegato arriva con la modalità', async () => {
    expect('saldi' in servizio).toBe(false);

    const crea = servizio.crea({
      nome: 'Bancomat Mario',
      tipo: 'Carta',
      titolareUtenteId: null,
      contoId: 3,
      icona: null,
    });
    const req = http.expectOne(BASE);
    expect(req.request.body).toEqual({
      nome: 'Bancomat Mario',
      tipo: 'Carta',
      titolareUtenteId: null,
      contoId: 3,
      icona: null,
    });
    req.flush({ id: 5, contoId: 3, contoNome: 'Conto BancaX' });
    expect(await crea).toEqual(expect.objectContaining({ contoNome: 'Conto BancaX' }));
  });

  it('imposta la predefinita con POST su /{id}/predefinita', async () => {
    const imposta = servizio.impostaPredefinita(4);

    const req = http.expectOne(`${BASE}/4/predefinita`);
    expect(req.request.method).toBe('POST');
    req.flush(null);
    await imposta;
  });
});
