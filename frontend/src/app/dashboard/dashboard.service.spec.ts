import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';

import { DashboardService } from './dashboard.service';

const BASE = 'http://api/api/v1/abitazioni/7/dashboard';

describe('DashboardService', () => {
  let servizio: DashboardService;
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
    servizio = TestBed.inject(DashboardService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('chiede le spese dell anno', async () => {
    const risposta = servizio.spese(2027);

    const req = http.expectOne((r) => r.url === `${BASE}/spese`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('anno')).toBe('2027');
    req.flush({ anno: 2027, mesi: [], totale: 0, totaleAnnoPrecedente: 0, categorie: [], membri: [] });
    expect((await risposta).anno).toBe(2027);
  });

  it('chiede le entrate dell anno', async () => {
    const risposta = servizio.entrate(2027);

    const req = http.expectOne((r) => r.url === `${BASE}/entrate`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('anno')).toBe('2027');
    req.flush({ anno: 2027, mesi: [], totale: 0, totaleAnnoPrecedente: 0, categorie: [] });
    expect((await risposta).anno).toBe(2027);
  });

  it('chiede le utenze dell anno', async () => {
    const risposta = servizio.utenze(2026);

    const req = http.expectOne((r) => r.url === `${BASE}/utenze`);
    expect(req.request.params.get('anno')).toBe('2026');
    req.flush({ anno: 2026, mesi: [], totale: 0, totaleAnnoPrecedente: 0, utenze: [] });
    expect((await risposta).anno).toBe(2026);
  });

  it('chiede i costi unitari con i soli estremi indicati', async () => {
    const senza = servizio.costiUnitari();
    const req1 = http.expectOne((r) => r.url === `${BASE}/costi-unitari`);
    expect(req1.request.params.keys()).toEqual([]);
    req1.flush({ dal: '2025-01', al: '2026-12', serie: [] });
    await senza;

    const con = servizio.costiUnitari('2026-01', '2027-06');
    const req2 = http.expectOne((r) => r.url === `${BASE}/costi-unitari`);
    expect(req2.request.params.get('dal')).toBe('2026-01');
    expect(req2.request.params.get('al')).toBe('2027-06');
    req2.flush({ dal: '2026-01', al: '2027-06', serie: [] });
    expect((await con).serie).toEqual([]);
  });
});
