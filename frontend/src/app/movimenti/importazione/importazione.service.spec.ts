import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../../core/abitazione-corrente.service';

import { type DatiImportazione, ImportazioneService } from './importazione.service';

const BASE = 'http://api/api/v1/abitazioni/7/importazioni';

describe('ImportazioneService', () => {
  let servizio: ImportazioneService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: AbitazioneCorrenteService,
          useValue: { urlApi: (r: string) => `http://api/api/v1/abitazioni/7/${r}` },
        },
      ],
    });
    servizio = TestBed.inject(ImportazioneService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('scarica il modello come blob e lo salva con il nome del file', async () => {
    const salva = vi.spyOn(servizio, 'salva').mockImplementation(() => undefined);
    const promessa = servizio.scaricaModello();

    const req = http.expectOne(`${BASE}/modello`);
    expect(req.request.method).toBe('GET');
    expect(req.request.responseType).toBe('blob');
    const blob = new Blob(['x']);
    req.flush(blob);
    await promessa;

    expect(salva).toHaveBeenCalledWith(blob, 'modello-movimenti.xlsx');
  });

  it("invia il file come multipart nel campo 'file'", async () => {
    const file = new File(['x'], 'spese.xlsx');
    const promessa = servizio.anteprima(file);

    const req = http.expectOne(`${BASE}/anteprima`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body instanceof FormData).toBe(true);
    expect((req.request.body as FormData).get('file')).toBeInstanceOf(File);
    req.flush({ righe: [], totali: { entrate: 0, uscite: 0 }, righeErrore: 0 });

    expect((await promessa).righeErrore).toBe(0);
  });

  it('conferma inviando le righe scelte', async () => {
    const riga: DatiImportazione = {
      data: '2027-01-10',
      tipo: 'Uscita',
      importo: 12.5,
      categoriaId: 3,
      modalitaPagamentoId: 1,
      fornitoreId: null,
      descrizione: null,
      riga: 2,
    };
    const promessa = servizio.conferma([riga]);

    const req = http.expectOne(`${BASE}/conferma`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ righe: [riga] });
    req.flush({ creati: 1 });

    expect(await promessa).toEqual({ creati: 1 });
  });
});
