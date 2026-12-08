import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { environment } from '../../../environments/environment';
import { AuthService } from '../auth.service';
import type { Movimento } from '../modelli';
import { SbloccoBiometricoService } from '../sblocco-biometrico.service';

import { CacheDatiService } from './cache-dati.service';
import { CodaMovimentiService, type OperazioneInCoda } from './coda-movimenti.service';
import { SincronizzazioneService } from './sincronizzazione.service';

const url = (abitazioneId: number) => `${environment.apiUrl}/api/v1/abitazioni/${abitazioneId}/movimenti`;

/** Coda in memoria con la stessa interfaccia usata dal sincronizzatore. */
class CodaFinta {
  readonly operazioni = signal<OperazioneInCoda[]>([]);
  readonly numero = computed(() => this.operazioni().length);
  carica = vi.fn(async () => undefined);
  async salva(op: OperazioneInCoda): Promise<void> {
    this.operazioni.update((e) =>
      [...e.filter((o) => o.chiaveClient !== op.chiaveClient), op].sort((a, b) => a.creatoIl.localeCompare(b.creatoIl)),
    );
  }
  async rimuovi(chiave: string): Promise<void> {
    this.operazioni.update((e) => e.filter((o) => o.chiaveClient !== chiave));
  }
  stato(chiave: string): OperazioneInCoda | undefined {
    return this.operazioni().find((o) => o.chiaveClient === chiave);
  }
}

function operazione(chiave: string, n: number, extra: Partial<OperazioneInCoda> = {}): OperazioneInCoda {
  return {
    chiaveClient: chiave,
    abitazioneId: 10,
    tipo: 'creaMovimento',
    richiesta: {
      tipo: 'Uscita',
      data: '2027-01-10',
      importo: n,
      categoriaId: 1,
      modalitaPagamentoId: 2,
      modalitaDestinazioneId: null,
      descrizione: null,
      chiaveClient: chiave,
    },
    anteprima: {
      categoriaNome: 'Palestra',
      modalitaNome: 'Conto',
      modalitaDestinazioneNome: null,
      abitazioneNome: 'Casa al mare',
    },
    stato: 'InAttesa',
    tentativi: 0,
    creatoIl: `2027-01-10T10:0${n}:00.000Z`,
    ...extra,
  };
}

const movimento = (id: number, extra: Partial<Movimento> = {}) => ({ id, data: '2027-01-10', ...extra });

describe('SincronizzazioneService', () => {
  let coda: CodaFinta;
  let http: HttpTestingController;
  let servizio: SincronizzazioneService;
  let onLine: ReturnType<typeof vi.spyOn>;
  const rinnovaToken = vi.fn();
  const toast = { create: vi.fn(async () => ({ present: vi.fn() })) };
  const cache = { aggiorna: vi.fn(async () => undefined) };

  beforeEach(() => {
    vi.clearAllMocks();
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    coda = new CodaFinta();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CodaMovimentiService, useValue: coda },
        { provide: CacheDatiService, useValue: cache },
        { provide: ToastController, useValue: toast },
        {
          provide: AuthService,
          useValue: { pronto: Promise.resolve(), utente: signal({ uid: 'mario' }), rinnovaToken },
        },
        { provide: SbloccoBiometricoService, useValue: { attendiSblocco: async () => true } },
      ],
    });
    servizio = TestBed.inject(SincronizzazioneService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    servizio.ferma();
    vi.useRealTimers();
    onLine.mockRestore();
    http.verify();
  });

  /** Attende che il sincronizzatore abbia inviato una richiesta (le await interne sono asincrone). */
  async function prossimaRichiesta(abitazioneId = 10) {
    // Solo microtask (funziona anche con i timer finti). match() toglie dall'elenco le richieste trovate.
    for (let i = 0; i < 500; i++) {
      const trovate = http.match(url(abitazioneId));
      if (trovate.length > 0) {
        return trovate;
      }
      await Promise.resolve();
    }
    throw new Error(`Nessuna richiesta verso ${url(abitazioneId)}`);
  }

  async function finche(condizione: () => boolean): Promise<void> {
    for (let i = 0; i < 500 && !condizione(); i++) {
      await Promise.resolve();
    }
    expect(condizione()).toBe(true);
  }

  async function avvia(...ops: OperazioneInCoda[]): Promise<{ fine: Promise<void> }> {
    for (const op of ops) {
      await coda.salva(op);
    }
    return { fine: servizio.avvia() };
  }

  it('Ritorno della rete: invia i 3 movimenti in ordine e li toglie dalla coda', async () => {
    onLine.mockReturnValue(false);
    await (
      await avvia(operazione('c', 3), operazione('a', 1), operazione('b', 2))
    ).fine;
    expect(http.match(url(10))).toEqual([]);

    onLine.mockReturnValue(true);
    window.dispatchEvent(new Event('online'));

    const inviati: number[] = [];
    for (let i = 1; i <= 3; i++) {
      const [req] = await prossimaRichiesta();
      inviati.push(req.request.body.importo);
      req.flush(movimento(i), { status: 201, statusText: 'Created' });
    }
    await finche(() => coda.numero() === 0);
    await servizio.sincronizza();
    expect(inviati).toEqual([1, 2, 3]);
    expect(servizio.sincronizzati()).toBe(1);
    expect(cache.aggiorna).toHaveBeenCalledTimes(3);
  });

  it('Server non raggiungibile: resta in coda e riprova dopo 5 s, 30 s e 2 min', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'Date'] });
    const { fine: avvio } = await avvia(operazione('a', 1), operazione('b', 2));

    (await prossimaRichiesta())[0].flush({}, { status: 503, statusText: 'Unavailable' });
    await avvio;
    expect(coda.stato('a')).toMatchObject({ stato: 'InAttesa', tentativi: 1 });
    // Ci si ferma al primo errore: il secondo non viene tentato.
    expect(http.match(url(10))).toEqual([]);

    await vi.advanceTimersByTimeAsync(4_999);
    expect(http.match(url(10))).toEqual([]);
    await vi.advanceTimersByTimeAsync(1);
    (await prossimaRichiesta())[0].flush({}, { status: 503, statusText: 'Unavailable' });
    await finche(() => coda.stato('a')?.tentativi === 2);

    await vi.advanceTimersByTimeAsync(29_999);
    expect(http.match(url(10))).toEqual([]);
    await vi.advanceTimersByTimeAsync(1);
    (await prossimaRichiesta())[0].error(new ProgressEvent('error'));
    await finche(() => coda.stato('a')?.tentativi === 3);

    await vi.advanceTimersByTimeAsync(120_000);
    const [req] = await prossimaRichiesta();
    req.flush(movimento(1), { status: 201, statusText: 'Created' });
    (await prossimaRichiesta())[0].flush(movimento(2), { status: 201, statusText: 'Created' });
    await finche(() => coda.numero() === 0);
  });

  it('un tentativo anticipato fallito non allunga l’attesa del tentativo programmato', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'Date'] });
    const { fine: avvio } = await avvia(operazione('a', 1));
    (await prossimaRichiesta())[0].flush({}, { status: 503, statusText: 'Unavailable' });
    await avvio;
    const previsto = coda.stato('a')?.prossimoTentativoIl;

    // Dopo 2 s (es. l'app torna visibile) si riprova subito, ancora senza successo.
    await vi.advanceTimersByTimeAsync(2_000);
    const anticipato = servizio.sincronizza();
    (await prossimaRichiesta())[0].error(new ProgressEvent('error'));
    await anticipato;
    expect(coda.stato('a')).toMatchObject({ stato: 'InAttesa', tentativi: 1, prossimoTentativoIl: previsto });

    // Il tentativo programmato resta a 5 s dal primo errore.
    await vi.advanceTimersByTimeAsync(2_999);
    expect(http.match(url(10))).toEqual([]);
    await vi.advanceTimersByTimeAsync(1);
    (await prossimaRichiesta())[0].flush(movimento(1), { status: 201, statusText: 'Created' });
    await finche(() => coda.numero() === 0);
  });

  it('App chiusa con coda: all’avvio rimette in attesa gli InInvio e li invia', async () => {
    const { fine: avvio } = await avvia(operazione('a', 1, { stato: 'InInvio' }));

    const [req] = await prossimaRichiesta();
    expect(req.request.body.chiaveClient).toBe('a');
    req.flush(movimento(1), { status: 201, statusText: 'Created' });
    await avvio;
    expect(coda.numero()).toBe(0);
  });

  it('Abitazione cambiata: invia all’abitazione in cui è stato inserito', async () => {
    const { fine: avvio } = await avvia(operazione('mare', 1, { abitazioneId: 20 }));

    const [req] = await prossimaRichiesta(20);
    req.flush(movimento(1), { status: 201, statusText: 'Created' });
    await avvio;
    expect(coda.numero()).toBe(0);
  });

  it('Risposta persa: il server risponde 200 con il movimento esistente e la coda si svuota', async () => {
    const { fine: avvio } = await avvia(operazione('a', 1));

    (await prossimaRichiesta())[0].flush(movimento(7), { status: 200, statusText: 'OK' });
    await avvio;

    expect(coda.numero()).toBe(0);
  });

  it('Categoria disattivata nel frattempo: 400 → DaCorreggere e le altre proseguono', async () => {
    const { fine: avvio } = await avvia(operazione('palestra', 1), operazione('spesa', 2));

    (await prossimaRichiesta())[0].flush(
      { title: 'Dati non validi', errors: { categoriaId: ['La categoria è disattivata.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    (await prossimaRichiesta())[0].flush(movimento(2), { status: 201, statusText: 'Created' });
    await avvio;

    expect(coda.operazioni().map((o) => o.chiaveClient)).toEqual(['palestra']);
    expect(coda.stato('palestra')).toMatchObject({
      stato: 'DaCorreggere',
      errore: { status: 400, messaggio: 'la categoria non è più attiva' },
    });
  });

  it('Non più membro: 404 → DaCorreggere con il nome dell’abitazione', async () => {
    const { fine: avvio } = await avvia(operazione('a', 1));

    (await prossimaRichiesta())[0].flush({ title: 'Non trovato' }, { status: 404, statusText: 'Not Found' });
    await avvio;

    expect(coda.stato('a')?.errore?.messaggio).toBe('non sei più membro di Casa al mare');
  });

  it('401: rinnova il token e reinvia', async () => {
    rinnovaToken.mockResolvedValue('ok');
    const { fine: avvio } = await avvia(operazione('a', 1));

    (await prossimaRichiesta())[0].flush({}, { status: 401, statusText: 'Unauthorized' });
    (await prossimaRichiesta())[0].flush(movimento(1), { status: 201, statusText: 'Created' });
    await avvio;

    expect(rinnovaToken).toHaveBeenCalledTimes(1);
    expect(coda.numero()).toBe(0);
  });

  it('401 con sessione non più valida: si ferma e la coda resta', async () => {
    rinnovaToken.mockResolvedValue('sessione');
    const { fine: avvio } = await avvia(operazione('a', 1), operazione('b', 2));

    (await prossimaRichiesta())[0].flush({}, { status: 401, statusText: 'Unauthorized' });
    await avvio;

    expect(coda.operazioni().map((o) => [o.chiaveClient, o.stato])).toEqual([
      ['a', 'InAttesa'],
      ['b', 'InAttesa'],
    ]);
    expect(http.match(url(10))).toEqual([]);
  });

  it('mostra gli avvisi soglia di tutti i movimenti inviati in un unico toast', async () => {
    const avviso = (categoriaNome: string) => ({
      sogliaId: 1,
      categoriaId: 1,
      categoriaNome,
      periodo: 'Mensile',
      inizioPeriodo: '2027-01-01',
      finePeriodo: '2027-01-31',
      importoSoglia: 100,
      percentualeAvviso: 80,
      speso: 90,
      percentualeRaggiunta: 90,
      superata: false,
    });
    const { fine: avvio } = await avvia(operazione('a', 1), operazione('b', 2));

    (await prossimaRichiesta())[0].flush(movimento(1, { avvisiSoglia: [avviso('Spesa')] as never }), {
      status: 201,
      statusText: 'Created',
    });
    (await prossimaRichiesta())[0].flush(movimento(2, { avvisiSoglia: [avviso('Casa')] as never }), {
      status: 201,
      statusText: 'Created',
    });
    await avvio;

    expect(toast.create).toHaveBeenCalledTimes(1);
    expect((toast.create.mock.calls[0] as unknown as [{ message: string }])[0].message.split('\n')).toHaveLength(2);
  });
});
