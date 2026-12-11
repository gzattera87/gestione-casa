import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { environment } from '../../environments/environment';

import { AmbienteService } from './ambiente.service';

describe('AmbienteService', () => {
  let servizio: AmbienteService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    servizio = TestBed.inject(AmbienteService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function caricaCon(risposta: object): Promise<void> {
    const caricamento = servizio.carica();
    http.expectOne(`${environment.apiUrl}/health`).flush(risposta);
    await caricamento;
  }

  it('mostra l etichetta fuori produzione', async () => {
    await caricaCon({ status: 'ok', ambiente: 'dev' });

    expect(servizio.etichetta()).toBe('DEV');
  });

  it('non mostra nulla in produzione', async () => {
    await caricaCon({ status: 'ok', ambiente: 'produzione' });

    expect(servizio.etichetta()).toBeNull();
  });

  it('legge la versione delle API', async () => {
    await caricaCon({ status: 'ok', ambiente: 'produzione', versione: '1.2.0+45.abc1234' });

    expect(servizio.versioneApi()).toBe('1.2.0+45.abc1234');
  });

  it('versione delle API nulla se /health non la dichiara', async () => {
    await caricaCon({ status: 'ok', ambiente: 'produzione' });

    expect(servizio.versioneApi()).toBeNull();
  });

  it('versione delle API nulla se il backend non risponde', async () => {
    const caricamento = servizio.carica();
    http.expectOne(`${environment.apiUrl}/health`).error(new ProgressEvent('error'));
    await caricamento;

    expect(servizio.versioneApi()).toBeNull();
  });

  it('non mostra nulla se il backend non risponde', async () => {
    const caricamento = servizio.carica();
    http.expectOne(`${environment.apiUrl}/health`).error(new ProgressEvent('error'));
    await caricamento;

    expect(servizio.etichetta()).toBeNull();
  });
});
