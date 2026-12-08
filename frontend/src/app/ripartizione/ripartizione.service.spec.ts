import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { environment } from '../../environments/environment';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { MovimentoRichiesta } from '../core/modelli';
import { provideCacheSoloServer } from '../core/offline/testing';
import { MovimentiService } from '../movimenti/movimenti.service';

import { RipartizioneService } from './ripartizione.service';

const BASE = 'http://api/api/v1/abitazioni/7';

describe('RipartizioneService', () => {
  let servizio: RipartizioneService;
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
    servizio = TestBed.inject(RipartizioneService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it("legge le impostazioni dell'abitazione corrente o di una indicata", async () => {
    const corrente = servizio.impostazioni();
    http.expectOne(`${BASE}/ripartizione`).flush({ attiva: false, dal: null, quote: [] });
    await corrente;

    const altra = servizio.impostazioni(9);
    http
      .expectOne(`${environment.apiUrl}/api/v1/abitazioni/9/ripartizione`)
      .flush({ attiva: false, dal: null, quote: [] });
    await altra;
  });

  it('salva le impostazioni con PUT', async () => {
    const richiesta = { attiva: true, dal: '2027-01-01', quote: [{ utenteId: 1, peso: 3 }] };
    const salva = servizio.salvaImpostazioni(richiesta, 9);

    const req = http.expectOne(`${environment.apiUrl}/api/v1/abitazioni/9/ripartizione`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual(richiesta);
    req.flush({ attiva: true, dal: '2027-01-01', quote: [] });
    await salva;
  });

  it('chiede i saldi con la data solo se indicata', async () => {
    const tutti = servizio.saldi();
    const senza = http.expectOne((r) => r.url === `${BASE}/ripartizione/saldi`);
    expect(senza.request.params.keys()).toEqual([]);
    senza.flush({ al: null, membri: [], trasferimenti: [] });
    await tutti;

    const aData = servizio.saldi('2027-01-31');
    const con = http.expectOne((r) => r.url === `${BASE}/ripartizione/saldi`);
    expect(con.request.params.get('al')).toBe('2027-01-31');
    con.flush({ al: '2027-01-31', membri: [], trasferimenti: [] });
    await aData;
  });

  it('chiede il dettaglio di un membro per mese', async () => {
    const dettaglio = servizio.dettaglio(4, 2027, 1);

    const req = http.expectOne((r) => r.url === `${BASE}/ripartizione/dettaglio`);
    expect(req.request.params.get('utenteId')).toBe('4');
    expect(req.request.params.get('anno')).toBe('2027');
    expect(req.request.params.get('mese')).toBe('1');
    req.flush({ utenteId: 4, nome: 'Anna', anno: 2027, mese: 1, uscite: [], pagato: 0, dovuto: 0 });
    await dettaglio;
  });

  it('gestisce i regolamenti', async () => {
    const richiesta = { daUtenteId: 2, aUtenteId: 1, importo: 120, data: '2027-01-31', nota: null };

    const crea = servizio.creaRegolamento(richiesta);
    const post = http.expectOne(`${BASE}/ripartizione/regolamenti`);
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual(richiesta);
    post.flush({ id: 5 });
    await crea;

    const modifica = servizio.modificaRegolamento(5, richiesta);
    const put = http.expectOne(`${BASE}/ripartizione/regolamenti/5`);
    expect(put.request.method).toBe('PUT');
    put.flush({ id: 5 });
    await modifica;

    const elimina = servizio.eliminaRegolamento(5);
    const del = http.expectOne(`${BASE}/ripartizione/regolamenti/5`);
    expect(del.request.method).toBe('DELETE');
    del.flush(null);
    await elimina;
  });
});

describe('MovimentiService con la ripartizione', () => {
  let servizio: MovimentiService;
  let http: HttpTestingController;

  const base: MovimentoRichiesta = {
    tipo: 'Uscita',
    data: '2027-01-10',
    importo: 60,
    categoriaId: 1,
    modalitaPagamentoId: 3,
    modalitaDestinazioneId: null,
    descrizione: null,
  };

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
    servizio = TestBed.inject(MovimentiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('senza pagatore il campo non viaggia: il server applica la proposta', async () => {
    const crea = servizio.crea(base);

    const req = http.expectOne(`${BASE}/movimenti`);
    expect('pagatoDa' in req.request.body).toBe(false);
    req.flush({ id: 1 });
    await crea;
  });

  it('i soldi comuni viaggiano come { utenteId: null }', async () => {
    const crea = servizio.crea({ ...base, pagatoDa: { utenteId: null }, divisione: 'Quote' });

    const req = http.expectOne(`${BASE}/movimenti`);
    expect(req.request.body.pagatoDa).toEqual({ utenteId: null });
    expect(JSON.stringify(req.request.body)).toContain('"pagatoDa":{"utenteId":null}');
    req.flush({ id: 1 });
    await crea;
  });
});
