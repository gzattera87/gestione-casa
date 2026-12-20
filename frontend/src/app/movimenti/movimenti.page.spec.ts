import { provideHttpClient } from '@angular/common/http';
import { computed, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AlertController, ModalController, type RefresherCustomEvent, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { CategorieService } from '../anagrafiche/categorie.service';
import { FornitoriService } from '../anagrafiche/fornitori.service';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { RicorrenzeService } from '../anagrafiche/ricorrenze.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Esecuzione, MovimentiMese, Movimento } from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { CodaMovimentiService, type OperazioneInCoda } from '../core/offline/coda-movimenti.service';
import { SincronizzazioneService } from '../core/offline/sincronizzazione.service';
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
  const sincronizzazione = { sincronizza: vi.fn() };
  const categorie = { elenco: vi.fn() };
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
    categorie.elenco.mockResolvedValue([]);
    sincronizzazione.sincronizza.mockResolvedValue(undefined);
    ripartizione.impostazioni.mockResolvedValue({ attiva: false, dal: null, quote: [] });

    await TestBed.configureTestingModule({
      imports: [MovimentiPage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        { provide: MovimentiService, useValue: movimenti },
        { provide: CategorieService, useValue: categorie },
        { provide: SincronizzazioneService, useValue: sincronizzazione },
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

  const trascinamento = () => {
    const complete = vi.fn().mockResolvedValue(undefined);
    return { complete, evento: { target: { complete } } as unknown as RefresherCustomEvent };
  };

  it('trascinando rilegge movimenti e anagrafiche con mese e filtri correnti e invia la coda', async () => {
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);
    fixture.componentInstance.spostaMese(-1);
    fixture.componentInstance.filtri.set({ categoriaId: 3 });
    fixture.componentInstance.cerca('affitto');
    await stabilizza(fixture);
    vi.clearAllMocks();

    const { complete, evento } = trascinamento();
    await fixture.componentInstance.aggiorna(evento);

    expect(movimenti.meseConOrigine).toHaveBeenCalledExactlyOnceWith(2027, 1, { categoriaId: 3, testo: 'affitto' });
    expect(categorie.elenco).toHaveBeenCalledTimes(1);
    expect(sincronizzazione.sincronizza).toHaveBeenCalledTimes(1);
    expect(esegui).not.toHaveBeenCalled();
    expect(complete).toHaveBeenCalledTimes(1);
  });

  it("chiude l'indicatore anche se le letture falliscono", async () => {
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);
    movimenti.meseConOrigine.mockRejectedValue(new Error('server'));
    categorie.elenco.mockRejectedValue(new Error('server'));

    const { complete, evento } = trascinamento();
    await fixture.componentInstance.aggiorna(evento);

    expect(complete).toHaveBeenCalledTimes(1);
  });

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

  it('ha la voce "Importa da Excel" che porta alla pagina di importazione', async () => {
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);
    const router = TestBed.inject(Router);
    const naviga = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    const voce = (fixture.nativeElement as HTMLElement)
      .querySelector('ion-icon[name="document-attach-outline"]')
      ?.closest<HTMLElement>('ion-button');
    expect(voce).not.toBeNull();
    voce!.click();

    expect(naviga).toHaveBeenCalledWith('/tabs/movimenti/importazione');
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

  describe('apertura del modulo con le anagrafiche pronte', () => {
    const sospesa = <T>() => {
      let concludi!: (valore: T) => void;
      const promessa = new Promise<T>((fine) => (concludi = fine));
      return { promessa, concludi };
    };
    let modali: { create: ReturnType<typeof vi.fn> };
    let elencoModalita: ReturnType<typeof vi.fn>;
    const conto = { id: 1, nome: 'Conto corrente', predefinita: true };

    beforeEach(() => {
      modali = TestBed.inject(ModalController) as unknown as typeof modali;
      modali.create.mockReset().mockResolvedValue({
        present: vi.fn(),
        onWillDismiss: vi.fn().mockResolvedValue({ role: 'cancel' }),
      });
      elencoModalita = (TestBed.inject(ModalitaPagamentoService) as unknown as { elenco: ReturnType<typeof vi.fn> })
        .elenco;
    });

    const proposte = () =>
      (modali.create.mock.lastCall![0] as { componentProps: { modalita: unknown[] } }).componentProps.modalita;

    it("«+» prima dell'abitazione: il modulo si apre a lettura conclusa, una volta sola", async () => {
      abitazioneId.set(null);
      const lettura = sospesa<unknown[]>();
      elencoModalita.mockReturnValue(lettura.promessa);
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);

      const prima = fixture.componentInstance.apri();
      const seconda = fixture.componentInstance.apri();
      abitazioneId.set(7);
      await stabilizza(fixture);
      expect(modali.create).not.toHaveBeenCalled();

      lettura.concludi([conto]);
      await Promise.all([prima, seconda]);

      expect(modali.create).toHaveBeenCalledTimes(1);
      expect(proposte()).toEqual([conto]);

      // Chiuso il modulo, se ne può aprire un altro.
      await fixture.componentInstance.apri();
      expect(modali.create).toHaveBeenCalledTimes(2);
    });

    it("lettura fallita: mostra l'errore e apre comunque il modulo", async () => {
      elencoModalita.mockRejectedValue(new Error('rete'));
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);

      await fixture.componentInstance.apri();

      expect(messaggi()).toHaveLength(1);
      expect(modali.create).toHaveBeenCalledTimes(1);
    });

    it('cambio di abitazione: propone solo le anagrafiche della nuova, anche se la vecchia arriva dopo', async () => {
      const vecchia = sospesa<unknown[]>();
      const nuova = sospesa<unknown[]>();
      elencoModalita.mockReturnValueOnce(vecchia.promessa).mockReturnValueOnce(nuova.promessa);
      const fixture = TestBed.createComponent(MovimentiPage);
      await stabilizza(fixture);
      abitazioneId.set(8);
      await stabilizza(fixture);

      const apertura = fixture.componentInstance.apri();
      nuova.concludi([{ ...conto, id: 2 }]);
      await apertura;
      vecchia.concludi([conto]);
      await stabilizza(fixture);
      await fixture.componentInstance.apri();

      expect(proposte()).toEqual([{ ...conto, id: 2 }]);
    });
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

  describe('importo nascosto', () => {
    const stipendio: Movimento = {
      ...affitto,
      id: 20,
      tipo: 'Entrata',
      importo: 2100,
      categoriaId: 1,
      categoriaNome: 'Stipendio',
      movimentoRicorrenteId: null,
      ricorrenzaNome: null,
      importoNascosto: true,
    };
    const regalo: Movimento = { ...stipendio, id: 21, importo: 80, categoriaId: 2, categoriaNome: 'Regali' };
    const spesa: Movimento = {
      ...affitto,
      id: 22,
      importo: 45.3,
      categoriaNome: 'Spesa alimentare',
      movimentoRicorrenteId: null,
      ricorrenzaNome: null,
      importoNascosto: false,
    };
    const gennaio: MovimentiMese = {
      anno: 2027,
      mese: 2,
      movimenti: [stipendio, regalo, spesa],
      totaleEntrate: 2180,
      totaleUscite: 45.3,
      saldo: 2134.7,
    };

    const el = (fixture: ComponentFixture<MovimentiPage>) => fixture.nativeElement as HTMLElement;
    const riga = (fixture: ComponentFixture<MovimentiPage>, indice: number) =>
      el(fixture).querySelectorAll<HTMLElement>('ion-item.movimento')[indice];
    const importo = (r: Element) => r.querySelector('ion-note.importo')?.textContent?.replace(/\s+/g, ' ').trim();
    const occhio = (r: Element) => r.querySelector<HTMLElement>('ion-button.mostra-importo');
    /** Ionic sposta `aria-label` dall'host al pulsante nativo, e lo aggiorna a ogni cambio. */
    const etichetta = (b: HTMLElement | null) =>
      b?.shadowRoot?.querySelector('button')?.getAttribute('aria-label') ?? b?.getAttribute('aria-label');

    /** Come stabilizza, più un frame: Stencil riflette `aria-label` e icone dei componenti Ionic al render successivo. */
    async function aggiorna(fixture: ComponentFixture<MovimentiPage>): Promise<void> {
      await stabilizza(fixture);
      await new Promise((fine) => requestAnimationFrame(fine));
      await stabilizza(fixture);
    }

    async function apriPagina(dati: MovimentiMese = gennaio): Promise<ComponentFixture<MovimentiPage>> {
      movimenti.mese.mockResolvedValue(dati);
      const fixture = TestBed.createComponent(MovimentiPage);
      await aggiorna(fixture);
      return fixture;
    }

    it('Elenco con importo nascosto: "+ ••••" e "Mostra importo", le altre righe come prima', async () => {
      const fixture = await apriPagina();

      expect(importo(riga(fixture, 0))).toBe('+ ••••');
      expect(etichetta(occhio(riga(fixture, 0)))).toBe('Mostra importo');
      expect(occhio(riga(fixture, 0))?.querySelector('ion-icon')?.getAttribute('name')).toBe('eye-outline');
      expect(importo(riga(fixture, 2))).toMatch(/^−.*45[.,]30/);
      expect(occhio(riga(fixture, 2))).toBeNull();
    });

    it("Mostrare l'importo di una riga: solo quella, senza aprire il dettaglio", async () => {
      const modali = TestBed.inject(ModalController) as unknown as { create: ReturnType<typeof vi.fn> };
      const fixture = await apriPagina();

      occhio(riga(fixture, 0))!.click();
      await aggiorna(fixture);

      expect(importo(riga(fixture, 0))).toMatch(/^\+.*2[.,]?100[.,]00/);
      expect(etichetta(occhio(riga(fixture, 0)))).toBe('Nascondi importo');
      expect(occhio(riga(fixture, 0))?.querySelector('ion-icon')?.getAttribute('name')).toBe('eye-off-outline');
      expect(importo(riga(fixture, 1))).toBe('+ ••••');
      expect(modali.create).not.toHaveBeenCalled();
    });

    it("Rinascondere l'importo: secondo tocco sull'occhio", async () => {
      const fixture = await apriPagina();

      occhio(riga(fixture, 0))!.click();
      await aggiorna(fixture);
      occhio(riga(fixture, 0))!.click();
      await aggiorna(fixture);

      expect(importo(riga(fixture, 0))).toBe('+ ••••');
      expect(etichetta(occhio(riga(fixture, 0)))).toBe('Mostra importo');
    });

    it('Ritorno alla scheda: lasciandola gli importi mostrati tornano nascosti', async () => {
      const fixture = await apriPagina();
      occhio(riga(fixture, 0))!.click();
      await aggiorna(fixture);

      fixture.componentInstance.ionViewWillLeave();
      fixture.componentInstance.ionViewWillEnter();
      await aggiorna(fixture);

      expect(importo(riga(fixture, 0))).toBe('+ ••••');
    });

    it('cambiando mese o abitazione gli importi mostrati tornano nascosti', async () => {
      const fixture = await apriPagina();
      const pagina = fixture.componentInstance;

      pagina.mostraOnasconde('m:20', new Event('click'));
      pagina.spostaMese(1);
      pagina.spostaMese(-1);
      await aggiorna(fixture);
      expect(pagina.mostrati().size).toBe(0);

      pagina.mostraOnasconde('m:20', new Event('click'));
      abitazioneId.set(8);
      await aggiorna(fixture);
      expect(pagina.mostrati().size).toBe(0);
    });

    it('Movimento in coda offline: "+ ••••" con l\'occhio se la categoria nasconde l\'importo', async () => {
      const categorie = TestBed.inject(CategorieService) as unknown as { elenco: ReturnType<typeof vi.fn> };
      categorie.elenco.mockResolvedValue([
        { id: 1, nome: 'Stipendio', tipo: 'Entrata', importoNascosto: true },
        { id: 3, nome: 'Spesa alimentare', tipo: 'Uscita', importoNascosto: false },
      ]);
      const entrata = operazione('k', {
        richiesta: { ...operazione('k').richiesta, tipo: 'Entrata', importo: 2100, categoriaId: 1 },
      });
      operazioni.set([entrata, operazione('s')]);
      const modali = TestBed.inject(ModalController) as unknown as { create: ReturnType<typeof vi.fn> };
      const fixture = await apriPagina(mese([spesa]));
      const inCoda = () => [...el(fixture).querySelectorAll('ion-list.da-sincronizzare ion-item')];

      expect(importo(inCoda()[0])).toBe('+ ••••');
      expect(etichetta(occhio(inCoda()[0]))).toBe('Mostra importo');
      expect(occhio(inCoda()[1])).toBeNull();

      occhio(inCoda()[0])!.click();
      await aggiorna(fixture);

      expect(importo(inCoda()[0])).toMatch(/^\+.*2[.,]?100[.,]00/);
      expect(modali.create).not.toHaveBeenCalled();
    });

    it("Categoria non nascosta: nessun occhio nell'elenco", async () => {
      const fixture = await apriPagina(mese([spesa, { ...affitto, importoNascosto: undefined }]));

      expect(el(fixture).querySelectorAll('ion-button.mostra-importo')).toHaveLength(0);
      expect(el(fixture).textContent).not.toContain('••••');
    });

    it("Totali invariati: entrate e saldo includono l'importo nascosto e restano visibili", async () => {
      const fixture = await apriPagina();

      const totali = el(fixture).querySelector('.totali')?.textContent ?? '';
      expect(totali).toMatch(/2[.,]?180[.,]00/);
      expect(totali).toMatch(/2[.,]?134[.,]70/);
      expect(totali).not.toContain('••••');
    });
  });
});
