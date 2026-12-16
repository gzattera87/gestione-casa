import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { environment } from '../../environments/environment';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';

import { DareAvereService } from './dare-avere.service';

const BASE = 'http://api/api/v1/abitazioni/7';

describe('DareAvereService', () => {
  let servizio: DareAvereService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AbitazioneCorrenteService, useValue: { urlApi: (r: string) => `${BASE}/${r}` } },
      ],
    });
    servizio = TestBed.inject(DareAvereService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function atteso(chiamata: Promise<unknown>, metodo: string, url: string, body: unknown = null): Promise<void> {
    const req = http.expectOne((r) => r.url === url);
    expect(req.request.method).toBe(metodo);
    expect(req.request.body).toEqual(body);
    req.flush({});
    await chiamata;
  }

  it('chiede le voci per stato, aperte se non indicato', async () => {
    const aperte = servizio.elenco();
    const primo = http.expectOne((r) => r.url === `${BASE}/dare-avere`);
    expect(primo.request.params.get('stato')).toBe('aperte');
    primo.flush({});
    await aperte;

    const saldate = servizio.elenco('saldate');
    const secondo = http.expectOne((r) => r.url === `${BASE}/dare-avere`);
    expect(secondo.request.params.get('stato')).toBe('saldate');
    secondo.flush({});
    await saldate;
  });

  it('crea, modifica ed elimina una voce', async () => {
    const richiesta = {
      tipo: 'Debito',
      controparte: 'Paolo',
      importo: 50,
      data: '2027-02-01',
      descrizione: null,
    } as const;

    await atteso(servizio.crea(richiesta), 'POST', `${BASE}/dare-avere`, richiesta);
    await atteso(servizio.modifica(3, richiesta), 'PUT', `${BASE}/dare-avere/3`, richiesta);
    await atteso(servizio.elimina(3), 'DELETE', `${BASE}/dare-avere/3`);
  });

  it('salda con POST e annulla con DELETE sul saldo', async () => {
    const saldo = { data: '2027-02-10', modalitaPagamentoId: 2 };

    await atteso(servizio.salda(5, saldo), 'POST', `${BASE}/dare-avere/5/saldo`, saldo);
    await atteso(servizio.annullaSaldo(5), 'DELETE', `${BASE}/dare-avere/5/saldo`);
  });

  it("salda un gruppo e annulla indicando l'ambito", async () => {
    const saldo = { data: '2027-02-10', modalitaPagamentoId: 2, vociIds: [5, 6] };
    await atteso(servizio.saldaGruppo(saldo), 'POST', `${BASE}/dare-avere/saldi`, saldo);

    for (const ambito of ['voce', 'gruppo'] as const) {
      const annulla = servizio.annullaSaldo(5, ambito);
      const req = http.expectOne((r) => r.url === `${BASE}/dare-avere/5/saldo`);
      expect(req.request.method).toBe('DELETE');
      expect(req.request.params.get('ambito')).toBe(ambito);
      req.flush({});
      await annulla;
    }
  });

  it('cerca le controparti per testo', async () => {
    const risposta = servizio.controparti('Lu');

    const req = http.expectOne((r) => r.url === `${BASE}/dare-avere/controparti`);
    expect(req.request.params.get('testo')).toBe('Lu');
    req.flush(['Luca']);
    expect(await risposta).toEqual(['Luca']);
  });

  it("legge e salva le impostazioni dell'abitazione corrente o di quella indicata", async () => {
    const richiesta = { categoriaDebitiId: 1, categoriaCreditiId: null };
    const altra = `${environment.apiUrl}/api/v1/abitazioni/9`;

    await atteso(servizio.impostazioni(), 'GET', `${BASE}/dare-avere/impostazioni`);
    await atteso(servizio.impostazioni(9), 'GET', `${altra}/dare-avere/impostazioni`);
    await atteso(servizio.salvaImpostazioni(richiesta, 9), 'PUT', `${altra}/dare-avere/impostazioni`, richiesta);
    await atteso(servizio.categorie(9), 'GET', `${altra}/categorie`);
  });
});
