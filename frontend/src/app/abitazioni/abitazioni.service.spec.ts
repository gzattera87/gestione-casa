import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { environment } from '../../environments/environment';

import { AbitazioniService } from './abitazioni.service';

const API = `${environment.apiUrl}/api/v1`;

describe('AbitazioniService', () => {
  let servizio: AbitazioniService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    servizio = TestBed.inject(AbitazioniService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('crea una nuova abitazione fuori dalle rotte di abitazione', async () => {
    const risposta = servizio.crea({ nome: 'Casa al mare', indirizzo: null });
    const req = http.expectOne(`${API}/abitazioni`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ nome: 'Casa al mare', indirizzo: null });
    req.flush({ id: 7, nome: 'Casa al mare', indirizzo: null, ruolo: 'Amministratore', numeroMembri: 1 });
    expect((await risposta).id).toBe(7);
  });

  it("usa l'Id esplicito per membri, ruoli e abbandono", async () => {
    const ruolo = servizio.cambiaRuolo(7, 3, 'Amministratore');
    const reqRuolo = http.expectOne(`${API}/abitazioni/7/membri/3`);
    expect(reqRuolo.request.method).toBe('PUT');
    expect(reqRuolo.request.body).toEqual({ ruolo: 'Amministratore' });
    reqRuolo.flush(null);
    await ruolo;

    const esci = servizio.abbandona(7);
    const reqEsci = http.expectOne(`${API}/abitazioni/7/membri/me`);
    expect(reqEsci.request.method).toBe('DELETE');
    reqEsci.flush(null);
    await esci;
  });

  it('genera un invito con il ruolo scelto', async () => {
    const invito = servizio.generaInvito(7, 'Membro');
    const req = http.expectOne(`${API}/abitazioni/7/inviti`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ ruolo: 'Membro' });
    req.flush({
      id: 1,
      ruolo: 'Membro',
      link: 'https://app/invito/abc',
      scadeIl: '',
      creatoDaNome: 'Mario',
      creatoIl: '',
    });
    expect((await invito).link).toBe('https://app/invito/abc');
  });

  it("anteprima e accettazione usano il codice dell'invito", async () => {
    const anteprima = servizio.anteprimaInvito('a-b_c');
    http.expectOne(`${API}/inviti/a-b_c`).flush({ abitazioneId: 7 });
    await anteprima;

    const accetta = servizio.accettaInvito('a-b_c');
    const req = http.expectOne(`${API}/inviti/a-b_c/accetta`);
    expect(req.request.method).toBe('POST');
    req.flush({ abitazioneId: 7 });
    expect(await accetta).toEqual({ abitazioneId: 7 });
  });

  it("l'anteprima di un invito non valido rifiuta con 410", async () => {
    const anteprima = servizio.anteprimaInvito('scaduto');
    http
      .expectOne(`${API}/inviti/scaduto`)
      .flush({ title: 'Invito non più valido' }, { status: 410, statusText: 'Gone' });
    await expect(anteprima).rejects.toMatchObject({ status: 410 });
  });
});
