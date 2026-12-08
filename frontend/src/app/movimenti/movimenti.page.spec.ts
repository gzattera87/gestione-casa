import { provideHttpClient } from '@angular/common/http';
import { computed, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertController, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { CategorieService } from '../anagrafiche/categorie.service';
import { FornitoriService } from '../anagrafiche/fornitori.service';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { RicorrenzeService } from '../anagrafiche/ricorrenze.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Esecuzione, MovimentiMese, Movimento } from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { CodaMovimentiService, type OperazioneInCoda } from '../core/offline/coda-movimenti.service';
import { RipartizioneService } from '../ripartizione/ripartizione.service';

import { MovimentiPage } from './movimenti.page';
import { MovimentiService } from './movimenti.service';

const affitto: Movimento = {
  id: 9,
  tipo: 'Uscita',
  data: '2027-02-05',
  importo: 750,
  categoriaId: 3,
  categoriaNome: 'Casa',
  modalitaPagamentoId: 1,
  modalitaNome: 'Conto corrente',
  modalitaDestinazioneId: null,
  modalitaDestinazioneNome: null,
  creatoDaUtenteId: 1,
  creatoDaNome: 'Mario',
  descrizione: null,
  creatoIl: '2027-02-07T08:00:00Z',
  modificatoIl: '2027-02-07T08:00:00Z',
  movimentoRicorrenteId: 4,
  ricorrenzaNome: 'Affitto',
};

const mese = (movimenti: Movimento[]): MovimentiMese => ({
  anno: 2027,
  mese: 2,
  movimenti,
  totaleEntrate: 0,
  totaleUscite: 750,
  saldo: -750,
});

const esecuzione = (movimentiCreati: number, avvisi: string[] = []): Esecuzione => ({
  movimentiCreati,
  bolletteCreate: 0,
  ricorrenze:
    movimentiCreati > 0 ? [{ id: 4, nome: 'Affitto', creati: movimentiCreati, avvisi, bolletteCreate: 0 }] : [],
});

const operazione = (chiave: string, extra: Partial<OperazioneInCoda> = {}): OperazioneInCoda => ({
  chiaveClient: chiave,
  abitazioneId: 7,
  tipo: 'creaMovimento',
  richiesta: {
    tipo: 'Uscita',
    data: '2027-02-10',
    importo: 45.3,
    categoriaId: 3,
    modalitaPagamentoId: 1,
    modalitaDestinazioneId: null,
    descrizione: null,
    chiaveClient: chiave,
  },
  anteprima: {
    categoriaNome: 'Spesa alimentare',
    modalitaNome: 'Contanti',
    modalitaDestinazioneNome: null,
    abitazioneNome: 'Casa al mare',
  },
  stato: 'InAttesa',
  tentativi: 0,
  creatoIl: '2027-02-10T10:00:00Z',
  ...extra,
});

describe('MovimentiPage', () => {
  const abitazioneId = signal<number | null>(7);
  const movimenti = {
    mese: vi.fn(),
    meseConOrigine: vi.fn(),
  };
  const operazioni = signal<OperazioneInCoda[]>([]);
  const coda = {
    operazioni,
    numero: computed(() => operazioni().length),
    delMese: (id: number, anno: number, m: number) =>
      operazioni().filter(
        (o) => o.abitazioneId === id && o.richiesta.data.startsWith(`${anno}-${String(m).padStart(2, '0')}`),
      ),
    elimina: vi.fn(async (chiave: string) => operazioni.update((e) => e.filter((o) => o.chiaveClient !== chiave))),
  };
  let onLine: ReturnType<typeof vi.spyOn>;
  const toast = { create: vi.fn() };
  const ripartizione = { impostazioni: vi.fn() };
  let esegui: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    vi.clearAllMocks();
    abitazioneId.set(7);
    operazioni.set([]);
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2027, 1, 15));
    movimenti.mese.mockResolvedValue(mese([affitto]));
    // Stessi dati di mese(), dal server, salvo diversa indicazione del singolo test.
    movimenti.meseConOrigine.mockImplementation(async (...args: unknown[]) => ({
      dati: await (movimenti.mese as (...a: unknown[]) => Promise<MovimentiMese>)(...args),
      origine: 'server',
      salvatoIl: null,
    }));
    toast.create.mockResolvedValue({ present: vi.fn() });
    ripartizione.impostazioni.mockResolvedValue({ attiva: false, dal: null, quote: [] });

    await TestBed.configureTestingModule({
      imports: [MovimentiPage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        { provide: MovimentiService, useValue: movimenti },
        { provide: CategorieService, useValue: { elenco: vi.fn().mockResolvedValue([]) } },
        { provide: ModalitaPagamentoService, useValue: { elenco: vi.fn().mockResolvedValue([]) } },
        { provide: FornitoriService, useValue: { elenco: vi.fn().mockResolvedValue([]) } },
        { provide: RipartizioneService, useValue: ripartizione },
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            me: signal(null),
            abitazioni: signal([]),
            abitazione: signal(null),
            abitazioneId,
            urlApi: (r: string) => `http://api/${r}`,
          },
        },
        { provide: ModalController, useValue: { create: vi.fn() } },
        { provide: AlertController, useValue: { create: vi.fn() } },
        { provide: ToastController, useValue: toast },
        { provide: CodaMovimentiService, useValue: coda },
      ],
    }).compileComponents();

    esegui = vi.spyOn(TestBed.inject(RicorrenzeService), 'esegui').mockResolvedValue(esecuzione(0));
  });

  afterEach(() => {
    onLine.mockRestore();
    vi.useRealTimers();
  });

  async function stabilizza(fixture: ComponentFixture<MovimentiPage>): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
  }

  const messaggi = () => toast.create.mock.calls.map(([opzioni]) => (opzioni as { message: string }).message);

  it('chiede la generazione una sola volta per abitazione nella sessione', async () => {
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);
    expect(esegui).toHaveBeenCalledTimes(1);

    fixture.componentInstance.ionViewWillEnter();
    fixture.componentInstance.ionViewWillEnter();
    await stabilizza(fixture);
    expect(esegui).toHaveBeenCalledTimes(1);

    abitazioneId.set(8);
    await stabilizza(fixture);
    expect(esegui).toHaveBeenCalledTimes(2);

    abitazioneId.set(7);
    await stabilizza(fixture);
    const altraIstanza = TestBed.createComponent(MovimentiPage);
    await stabilizza(altraIstanza);
    expect(esegui).toHaveBeenCalledTimes(2);
  });

  it('senza movimenti registrati non mostra toast e non ricarica', async () => {
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    expect(messaggi()).toEqual([]);
    expect(movimenti.mese).toHaveBeenCalledTimes(1);
  });

  it('con movimenti registrati ricarica il mese e lo segnala, con gli avvisi a parte', async () => {
    esegui.mockResolvedValue(
      esecuzione(2, ['La modalità di pagamento di "Affitto" è disattivata: aggiorna la ricorrenza.']),
    );
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    expect(movimenti.mese).toHaveBeenCalledTimes(2);
    expect(messaggi()).toEqual([
      'Registrati 2 movimenti ricorrenti',
      'La modalità di pagamento di "Affitto" è disattivata: aggiorna la ricorrenza.',
    ]);
  });

  it("al singolare: 'Registrato 1 movimento ricorrente'", async () => {
    esegui.mockResolvedValue(esecuzione(1));
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    expect(messaggi()).toEqual(['Registrato 1 movimento ricorrente']);
  });

  it("Messaggio all'apertura: con bollette 'Registrati da ricorrenze: 1 movimento, 1 bolletta'", async () => {
    esegui.mockResolvedValue({ ...esecuzione(1), bolletteCreate: 1 });
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    expect(movimenti.mese).toHaveBeenCalledTimes(2);
    expect(messaggi()).toEqual(['Registrati da ricorrenze: 1 movimento, 1 bolletta']);
  });

  it("se la generazione fallisce si riprova all'apertura successiva", async () => {
    esegui.mockRejectedValueOnce(new Error('offline'));
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    abitazioneId.set(8);
    await stabilizza(fixture);
    abitazioneId.set(7);
    await stabilizza(fixture);

    expect(esegui).toHaveBeenCalledTimes(3);
  });

  it("mostra l'icona della ripetizione sui movimenti generati", async () => {
    movimenti.mese.mockResolvedValue(
      mese([affitto, { ...affitto, id: 10, movimentoRicorrenteId: null, ricorrenzaNome: null }]),
    );
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    const icone = fixture.nativeElement.querySelectorAll('ion-icon.ricorrente');
    expect(icone).toHaveLength(1);
    expect(icone[0].getAttribute('aria-label')).toBe('Da ricorrenza: Affitto');
  });

  it('sotto le uscite ripartite mostra chi ha pagato e in quante parti', async () => {
    movimenti.mese.mockResolvedValue(
      mese([
        {
          ...affitto,
          pagatoDaUtenteId: 1,
          pagatoDaNome: 'Mario',
          divisione: 'Quote',
          quote: [
            { utenteId: 1, nome: 'Mario', importo: 375 },
            { utenteId: 2, nome: 'Anna', importo: 375 },
          ],
        },
        { ...affitto, id: 10, pagatoDaUtenteId: 2, pagatoDaNome: 'Anna', divisione: 'Personale' },
        { ...affitto, id: 11, pagatoDaUtenteId: null, pagatoDaNome: null, divisione: null },
      ]),
    );
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    const righe = [...fixture.nativeElement.querySelectorAll('p.ripartita')].map((p: Element) => p.textContent?.trim());
    expect(righe).toEqual(['Pagato da Mario · diviso in 2', 'Pagato da Anna · solo sua']);
  });

  it('Elenco con fornitore: "Categoria · Fornitore" nella riga', async () => {
    const spesa: Movimento = {
      ...affitto,
      id: 12,
      importo: 45.3,
      categoriaNome: 'Spesa alimentare',
      fornitoreId: 20,
      fornitoreNome: 'Esselunga',
      movimentoRicorrenteId: null,
      ricorrenzaNome: null,
    };
    movimenti.mese.mockResolvedValue(
      mese([spesa, { ...spesa, id: 13, descrizione: 'Pane e latte' }, { ...spesa, id: 14, fornitoreNome: null }]),
    );
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    const righe = [...(fixture.nativeElement as HTMLElement).querySelectorAll('ion-item.movimento')];
    const titolo = (r: Element) => r.querySelector('h2')?.textContent?.replace(/\s+/g, ' ').trim();
    const dettaglio = (r: Element) => r.querySelector('p.dettaglio')?.textContent?.replace(/\s+/g, ' ').trim();
    expect(righe.map(titolo)).toEqual(['Spesa alimentare · Esselunga', 'Pane e latte', 'Spesa alimentare']);
    expect(dettaglio(righe[1])).toBe('Spesa alimentare · Esselunga · Conto corrente · Mario');
  });

  it('Filtro per fornitore: i filtri scelti chiedono il mese con fornitoreId', async () => {
    const modali = TestBed.inject(ModalController) as unknown as { create: ReturnType<typeof vi.fn> };
    modali.create.mockResolvedValue({
      present: vi.fn(),
      onWillDismiss: vi.fn().mockResolvedValue({ role: 'applica', data: { fornitoreId: 20 } }),
    });
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    await fixture.componentInstance.apriFiltri();
    await stabilizza(fixture);

    expect(modali.create).toHaveBeenCalledWith(
      expect.objectContaining({ componentProps: expect.objectContaining({ fornitori: [] }) }),
    );
    expect(movimenti.mese).toHaveBeenLastCalledWith(2027, 2, expect.objectContaining({ fornitoreId: 20 }));
    expect(fixture.componentInstance.filtriAttivi()).toBe(1);
  });

  it('passa al modale le impostazioni della ripartizione', async () => {
    const impostazioni = { attiva: true, dal: '2027-01-01', quote: [] };
    ripartizione.impostazioni.mockResolvedValue(impostazioni);
    const modali = TestBed.inject(ModalController) as unknown as { create: ReturnType<typeof vi.fn> };
    modali.create.mockResolvedValue({
      present: vi.fn(),
      onWillDismiss: vi.fn().mockResolvedValue({ role: 'cancel' }),
    });
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    await fixture.componentInstance.apri();

    expect(modali.create).toHaveBeenCalledWith(
      expect.objectContaining({ componentProps: expect.objectContaining({ ripartizione: impostazioni }) }),
    );
  });

  describe('offline', () => {
    const testo = (fixture: ComponentFixture<MovimentiPage>, selettore: string): string[] =>
      [...(fixture.nativeElement as HTMLElement).querySelectorAll(selettore)].map(
        (e) => e.textContent?.replace(/\s+/g, ' ').trim() ?? '',
      );

    it('Spesa senza rete: in cima come "Da sincronizzare", esclusa dai totali con la nota', async () => {
      operazioni.set([
        operazione('k'),
        operazione('altro-mese', { richiesta: { ...operazione('x').richiesta, data: '2027-03-01' } }),
      ]);
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);

      expect(testo(fixture, 'ion-list.da-sincronizzare ion-list-header')).toEqual(['Da sincronizzare']);
      expect(testo(fixture, 'ion-list.da-sincronizzare ion-item h2')).toEqual(['Spesa alimentare']);
      expect(testo(fixture, '.nota-totali')).toEqual(['esclusi 1 movimento non sincronizzato']);
      // I totali restano quelli del server.
      expect(testo(fixture, '.totali')[0]).toMatch(/750[.,]00/);
    });

    it('Apertura senza rete: banner con la data dei dati salvati', async () => {
      movimenti.meseConOrigine.mockResolvedValue({
        dati: mese([affitto]),
        origine: 'cache',
        salvatoIl: new Date(2027, 1, 8, 10, 37).toISOString(),
      });
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);

      expect(testo(fixture, '.banner-cache')).toEqual(['Offline · dati del 08/02 alle 10:37']);
    });

    it('Mese mai consultato: "Dati non disponibili offline" invece di un elenco vuoto', async () => {
      movimenti.meseConOrigine.mockRejectedValue(new DatiNonDisponibiliOffline());
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);

      expect(testo(fixture, '.vuoto')).toEqual(['Dati non disponibili offline']);
      expect(messaggi()).toEqual([]);
    });

    it('Correzione: "Correggi" apre il modale sul movimento in coda; "Scarta" lo toglie', async () => {
      const daCorreggere = operazione('k', {
        stato: 'DaCorreggere',
        errore: { status: 400, messaggio: 'la categoria non è più attiva' },
      });
      operazioni.set([daCorreggere]);
      const modali = TestBed.inject(ModalController) as unknown as { create: ReturnType<typeof vi.fn> };
      modali.create.mockResolvedValue({
        present: vi.fn(),
        onWillDismiss: vi.fn().mockResolvedValue({ role: 'inCoda' }),
      });
      const alert = TestBed.inject(AlertController) as unknown as { create: ReturnType<typeof vi.fn> };
      alert.create.mockResolvedValue({
        present: vi.fn(),
        onDidDismiss: vi.fn().mockResolvedValue({ role: 'destructive' }),
      });
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);

      expect(testo(fixture, '.motivo')).toEqual(['Da correggere: la categoria non è più attiva']);
      expect(testo(fixture, 'ion-button.correggi')).toEqual(['Correggi']);

      (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('ion-button.correggi')!.click();
      await stabilizza(fixture);
      expect(modali.create).toHaveBeenCalledWith(
        expect.objectContaining({ componentProps: expect.objectContaining({ inCoda: daCorreggere }) }),
      );

      (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('ion-button.scarta')!.click();
      await stabilizza(fixture);
      expect(coda.elimina).toHaveBeenCalledWith('k');
      expect(testo(fixture, 'ion-list.da-sincronizzare')).toEqual([]);
    });

    it('Non più membro: solo "Scarta"', async () => {
      operazioni.set([
        operazione('k', {
          stato: 'DaCorreggere',
          errore: { status: 404, messaggio: 'non sei più membro di Casa al mare' },
        }),
      ]);
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);

      expect(testo(fixture, '.motivo')).toEqual(['Da correggere: non sei più membro di Casa al mare']);
      expect(testo(fixture, 'ion-button.correggi')).toEqual([]);
      expect(testo(fixture, 'ion-button.scarta')).toEqual(['Scarta']);
    });

    it('Azioni che richiedono la rete: offline non si modifica né elimina un movimento sincronizzato', async () => {
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);
      onLine.mockReturnValue(false);
      const modali = TestBed.inject(ModalController) as unknown as { create: ReturnType<typeof vi.fn> };
      const alert = TestBed.inject(AlertController) as unknown as { create: ReturnType<typeof vi.fn> };

      await fixture.componentInstance.apri(affitto);
      await fixture.componentInstance.elimina(affitto, { close: vi.fn() } as never);

      expect(modali.create).not.toHaveBeenCalled();
      expect(alert.create).not.toHaveBeenCalled();
      expect(messaggi()).toEqual(['Serve la connessione', 'Serve la connessione']);
    });
  });
});
