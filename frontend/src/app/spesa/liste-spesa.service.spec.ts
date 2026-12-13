import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { IDBFactory } from 'fake-indexeddb';
import { vi } from 'vitest';

import { environment } from '../../environments/environment';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { ListaSpesa } from '../core/modelli';
import { ArchivioUtenteService } from '../core/offline/archivio-locale';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';

import { ListeSpesaService } from './liste-spesa.service';

const BASE = `${environment.apiUrl}/api/v1/abitazioni/7/liste-spesa`;
const LISTA: ListaSpesa = { id: 3, nome: 'Supermercato', articoli: [] };

describe('ListeSpesaService', () => {
  let servizio: ListeSpesaService;
  let http: HttpTestingController;

  beforeEach(() => {
    globalThis.indexedDB = new IDBFactory();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            abitazioneId: () => 7,
            urlApi: (risorsa: string) => `${environment.apiUrl}/api/v1/abitazioni/7/${risorsa}`,
          },
        },
        { provide: ArchivioUtenteService, useValue: archivioInMemoria() },
      ],
    });
    servizio = TestBed.inject(ListeSpesaService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http.verify();
  });

  function archivioInMemoria(): Partial<ArchivioUtenteService> {
    const voci = new Map<string, unknown>();
    const archivio = {
      leggi: async (_store: string, chiave: string) => voci.get(chiave),
      scrivi: async (_store: string, valore: unknown, chiave: string) => void voci.set(chiave, valore),
      chiavi: async () => [...voci.keys()],
      cancella: async (_store: string, chiave: string) => void voci.delete(chiave),
    };
    return { archivio: async () => archivio } as unknown as Partial<ArchivioUtenteService>;
  }

  it('usa le rotte delle liste e degli articoli', () => {
    const richiesta = { nome: 'Latte', quantita: '2 l', nota: null };
    void servizio.crea('Supermercato');
    void servizio.rinomina(3, 'Ferramenta');
    void servizio.elimina(3);
    void servizio.aggiungiArticolo(3, richiesta);
    void servizio.modificaArticolo(3, 9, richiesta);
    void servizio.eliminaArticolo(3, 9);
    void servizio.impostaAcquistato(3, 9, true);
    void servizio.rimuoviAcquistati(3);

    const attese: [string, string, unknown][] = [
      ['POST', BASE, { nome: 'Supermercato' }],
      ['PUT', `${BASE}/3`, { nome: 'Ferramenta' }],
      ['DELETE', `${BASE}/3`, null],
      ['POST', `${BASE}/3/articoli`, richiesta],
      ['PUT', `${BASE}/3/articoli/9`, richiesta],
      ['DELETE', `${BASE}/3/articoli/9`, null],
      ['PUT', `${BASE}/3/articoli/9/acquistato`, { acquistato: true }],
      ['DELETE', `${BASE}/3/articoli/acquistati`, null],
    ];
    for (const [metodo, url, corpo] of attese) {
      const chiamata = http.expectOne((r) => r.method === metodo && r.url === url);
      expect(chiamata.request.body).toEqual(corpo);
      chiamata.flush(null);
    }
  });

  it('offline rilegge la lista salvata con la sua data', async () => {
    const online = servizio.listaConOrigine(3);
    http.expectOne(`${BASE}/3`).flush(LISTA);
    expect((await online).origine).toBe('server');

    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    const offline = await servizio.listaConOrigine(3);

    expect(offline.origine).toBe('cache');
    expect(offline.dati).toEqual(LISTA);
    expect(offline.salvatoIl).not.toBeNull();
  });

  it('offline rilegge l’elenco salvato', async () => {
    const elenco = [{ id: 3, nome: 'Supermercato', daAcquistare: 1, totale: 2 }];
    const online = servizio.elencoConOrigine();
    http.expectOne(BASE).flush(elenco);
    await online;

    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);

    expect((await servizio.elencoConOrigine()).dati).toEqual(elenco);
  });

  it('offline una lista mai aperta non ha dati', async () => {
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);

    await expect(servizio.listaConOrigine(99)).rejects.toBeInstanceOf(DatiNonDisponibiliOffline);
  });
});
