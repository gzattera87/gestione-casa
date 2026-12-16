import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ModalController, ToastController } from '@ionic/angular';
import { TimeoutError } from 'rxjs';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type {
  Categoria,
  Fornitore,
  ImpostazioniRipartizione,
  ModalitaPagamento,
  Movimento,
  MovimentoRichiesta,
} from '../core/modelli';
import { CodaMovimentiService } from '../core/offline/coda-movimenti.service';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';
import { SERVE_CONNESSIONE } from '../shared/serve-connessione';

import { oggiIso } from './importi';
import { MovimentiService } from './movimenti.service';
import { MESSAGGIO_IN_CODA, MovimentoModaleComponent } from './movimento-modale.component';

const categoria = (
  id: number,
  nome: string,
  tipo: 'Entrata' | 'Uscita',
  attiva = true,
  modalitaPagamentoId: number | null = null,
  fornitoreId: number | null = null,
): Categoria => ({
  id,
  nome,
  tipo,
  icona: null,
  colore: null,
  ordine: id,
  diSistema: false,
  attiva,
  modalitaPagamentoId,
  modalitaPagamentoNome: null,
  fornitoreId,
  fornitoreNome: null,
  soglie: [],
  importoNascosto: false,
});

const modalita = (id: number, nome: string, predefinita = false, attiva = true): ModalitaPagamento => ({
  id,
  nome,
  tipo: 'Conto',
  titolareUtenteId: null,
  titolareNome: null,
  contoId: null,
  contoNome: null,
  intestatarioUnicoContoId: null,
  utilizzabilePerEntrate: true,
  icona: null,
  ordine: id,
  predefinita,
  attiva,
});

const CATEGORIE = [
  categoria(1, 'Spesa', 'Uscita'),
  categoria(2, 'Stipendio', 'Entrata'),
  categoria(3, 'Vecchia', 'Uscita', false),
];
const MODALITA = [modalita(10, 'Contanti'), modalita(11, 'Conto corrente', true)];

describe('MovimentoModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true), create: vi.fn() };
  const coda = {
    accoda: vi.fn(async (abitazioneId: number, richiesta: unknown, anteprima: unknown) => ({
      abitazioneId,
      richiesta,
      anteprima,
    })),
    aggiorna: vi.fn(async () => ({})),
  };
  const toastCreati: { message: string }[] = [];
  const toast = {
    create: vi.fn(async (opzioni: { message: string }) => {
      toastCreati.push(opzioni);
      return { present: vi.fn() };
    }),
  };
  let onLine: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    vi.clearAllMocks();
    toastCreati.length = 0;
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    TestBed.configureTestingModule({
      imports: [MovimentoModaleComponent],
      providers: [
        { provide: MovimentiService, useValue: servizio },
        { provide: ModalController, useValue: modale },
        { provide: CodaMovimentiService, useValue: coda },
        { provide: ToastController, useValue: toast },
        {
          provide: AbitazioneCorrenteService,
          useValue: { abitazioneId: () => 7, abitazione: () => ({ id: 7, nome: 'Casa Milano' }) },
        },
      ],
    });
  });

  afterEach(() => onLine.mockRestore());

  it('un saldo dare/avere è in sola lettura con la nota e non si salva', async () => {
    const fixture = TestBed.createComponent(MovimentoModaleComponent);
    fixture.componentRef.setInput('categorie', CATEGORIE);
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.componentRef.setInput('movimento', {
      id: 8,
      tipo: 'Uscita',
      data: '2027-02-10',
      importo: 50,
      categoriaId: 1,
      modalitaPagamentoId: 10,
      modalitaDestinazioneId: null,
      descrizione: 'Debito verso Paolo',
      daDareAvere: true,
    } as Movimento);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    await fixture.componentInstance.salva();

    expect(fixture.componentInstance.form.disabled).toBe(true);
    expect(el.querySelector('.da-dare-avere')?.textContent).toContain('Generato dal saldo di una voce dare/avere');
    expect([...el.querySelectorAll('ion-button')].some((b) => b.textContent?.includes('Salva'))).toBe(false);
    expect(servizio.modifica).not.toHaveBeenCalled();
  });

  describe('offline', () => {
    it('Spesa al supermercato senza rete: in coda con il messaggio dedicato', async () => {
      onLine.mockReturnValue(false);
      const c = crea();
      c.form.patchValue({ importo: '45,30', categoriaId: 1 });

      await c.salva();

      expect(servizio.crea).not.toHaveBeenCalled();
      expect(coda.accoda).toHaveBeenCalledWith(
        7,
        expect.objectContaining({ tipo: 'Uscita', importo: 45.3, categoriaId: 1, chiaveClient: expect.any(String) }),
        {
          categoriaNome: 'Spesa',
          modalitaNome: 'Conto corrente',
          modalitaDestinazioneNome: null,
          fornitoreNome: null,
          abitazioneNome: 'Casa Milano',
        },
      );
      expect(toastCreati.map((t) => t.message)).toEqual([MESSAGGIO_IN_CODA]);
      expect(modale.dismiss).toHaveBeenCalledWith(expect.objectContaining({ abitazioneId: 7 }), 'inCoda');
    });

    it('Rete che cade durante il salvataggio: timeout → in coda con la stessa chiave', async () => {
      servizio.crea.mockRejectedValue(new TimeoutError());
      const c = crea();
      c.form.patchValue({ importo: '12', categoriaId: 1 });

      await c.salva();

      const inviata = servizio.crea.mock.calls[0][0] as MovimentoRichiesta;
      expect(coda.accoda).toHaveBeenCalledWith(
        7,
        expect.objectContaining({ chiaveClient: inviata.chiaveClient }),
        expect.anything(),
      );
      expect(c.errore()).toBeNull();
      expect(modale.dismiss).toHaveBeenCalledWith(expect.anything(), 'inCoda');
    });

    it('anche un errore di rete (status 0) mette in coda', async () => {
      servizio.crea.mockRejectedValue(new HttpErrorResponse({ status: 0 }));
      const c = crea();
      c.form.patchValue({ importo: '12', categoriaId: 1 });

      await c.salva();

      expect(coda.accoda).toHaveBeenCalledTimes(1);
    });

    it('un rifiuto del server non va in coda; il nuovo tentativo usa la stessa chiave', async () => {
      servizio.crea.mockRejectedValueOnce(
        new HttpErrorResponse({ status: 400, error: { errors: { categoriaId: ['La categoria è disattivata.'] } } }),
      );
      servizio.crea.mockResolvedValueOnce({ id: 9 });
      const c = crea();
      c.form.patchValue({ importo: '12', categoriaId: 1 });

      await c.salva();
      expect(c.errore()).toBe('La categoria è disattivata.');
      expect(coda.accoda).not.toHaveBeenCalled();
      await c.salva();

      const [primo, secondo] = servizio.crea.mock.calls.map((x) => (x[0] as MovimentoRichiesta).chiaveClient);
      expect(primo).toBeTruthy();
      expect(secondo).toBe(primo);
      expect(modale.dismiss).toHaveBeenCalledWith({ id: 9 }, 'salvato');
    });

    it('un movimento in coda si corregge sul dispositivo con la stessa chiave', async () => {
      onLine.mockReturnValue(false);
      const fixture = TestBed.createComponent(MovimentoModaleComponent);
      fixture.componentRef.setInput('categorie', CATEGORIE);
      fixture.componentRef.setInput('modalita', MODALITA);
      fixture.componentRef.setInput('inCoda', {
        chiaveClient: 'k-1',
        abitazioneId: 20,
        tipo: 'creaMovimento',
        richiesta: {
          tipo: 'Uscita',
          data: '2027-01-10',
          importo: 45.3,
          categoriaId: 1,
          modalitaPagamentoId: 10,
          modalitaDestinazioneId: null,
          descrizione: null,
          chiaveClient: 'k-1',
        },
        anteprima: {
          categoriaNome: 'Spesa',
          modalitaNome: 'Contanti',
          modalitaDestinazioneNome: null,
          abitazioneNome: 'Casa al mare',
        },
        stato: 'DaCorreggere',
        tentativi: 1,
        creatoIl: '2027-01-10T10:00:00Z',
      });
      fixture.detectChanges();
      const c = fixture.componentInstance;
      expect(c.form.controls.importo.value).toBe('45,30');
      // La modalità scelta all'inserimento resta (non torna la predefinita).
      expect(c.form.controls.modalitaPagamentoId.value).toBe(10);

      c.form.patchValue({ importo: '54,30' });
      await c.salva();

      expect(coda.aggiorna).toHaveBeenCalledWith(
        'k-1',
        expect.objectContaining({ importo: 54.3 }),
        expect.objectContaining({ abitazioneNome: 'Casa al mare' }),
      );
      expect(coda.accoda).not.toHaveBeenCalled();
      expect(modale.dismiss).toHaveBeenCalledWith(expect.anything(), 'inCoda');
    });

    it('offline non modifica un movimento già sincronizzato', async () => {
      onLine.mockReturnValue(false);
      const fixture = TestBed.createComponent(MovimentoModaleComponent);
      fixture.componentRef.setInput('categorie', CATEGORIE);
      fixture.componentRef.setInput('modalita', MODALITA);
      fixture.componentRef.setInput('movimento', {
        id: 3,
        tipo: 'Uscita',
        data: '2027-01-10',
        importo: 10,
        categoriaId: 1,
        categoriaNome: 'Spesa',
        modalitaPagamentoId: 10,
        modalitaNome: 'Contanti',
        modalitaDestinazioneId: null,
        modalitaDestinazioneNome: null,
        creatoDaUtenteId: 1,
        creatoDaNome: 'Mario',
        descrizione: null,
        creatoIl: '',
        modificatoIl: '',
      });
      fixture.detectChanges();

      await fixture.componentInstance.salva();

      expect(fixture.componentInstance.errore()).toBe(SERVE_CONNESSIONE);
      expect(servizio.modifica).not.toHaveBeenCalled();
      expect(modale.dismiss).not.toHaveBeenCalled();
    });
  });

  function crea() {
    const fixture = TestBed.createComponent(MovimentoModaleComponent);
    fixture.componentRef.setInput('categorie', CATEGORIE);
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  describe('modalità proposte per le entrate', () => {
    // Vista di Anna: le modalità di Mario non sono utilizzabili per le sue entrate.
    const diMario = (id: number, nome: string): ModalitaPagamento => ({
      ...modalita(id, nome),
      utilizzabilePerEntrate: false,
    });
    const DI_ANNA = [
      modalita(11, 'Conto corrente', true),
      modalita(20, 'Bonifico Anna'),
      diMario(21, 'Bonifico Mario'),
      diMario(22, 'Bancomat Mario'),
    ];

    function creaDiAnna(categorie: Categoria[] = CATEGORIE, movimento: Movimento | null = null) {
      const fixture = TestBed.createComponent(MovimentoModaleComponent);
      fixture.componentRef.setInput('categorie', categorie);
      fixture.componentRef.setInput('modalita', DI_ANNA);
      fixture.componentRef.setInput('movimento', movimento);
      fixture.detectChanges();
      return fixture.componentInstance;
    }

    const nomi = (c: MovimentoModaleComponent) => c.modalitaProposte().map((m) => m.nome);

    it('con Entrata nasconde le modalità di altri, con Uscita le mostra tutte', () => {
      const c = creaDiAnna();
      expect(nomi(c)).toContain('Bancomat Mario');

      c.form.controls.tipo.setValue('Entrata');

      expect(nomi(c)).toEqual(['Conto corrente', 'Bonifico Anna']);
      expect(c.form.controls.modalitaPagamentoId.value).toBe(11);
    });

    it('la modalità abituale non utilizzabile lascia il campo vuoto', () => {
      const c = creaDiAnna(CATEGORIE.map((x) => (x.id === 2 ? { ...x, modalitaPagamentoId: 21 } : x)));
      c.form.controls.tipo.setValue('Entrata');

      c.form.controls.categoriaId.setValue(2);

      expect(c.form.controls.modalitaPagamentoId.value).toBeNull();
    });

    it('passando da uscita a entrata svuota la modalità di altri', () => {
      const c = creaDiAnna();
      c.form.controls.modalitaPagamentoId.setValue(22);
      c.modalitaScelta();

      c.form.controls.tipo.setValue('Entrata');

      expect(c.form.controls.modalitaPagamentoId.value).toBeNull();
    });

    it('vale anche modificando un uscita registrata con la modalità di un altro', () => {
      const uscita = { id: 5, tipo: 'Uscita', data: '2027-01-10', importo: 45, categoriaId: 1 } as Movimento;
      const c = creaDiAnna(CATEGORIE, { ...uscita, modalitaPagamentoId: 22, modalitaDestinazioneId: null });

      c.form.controls.tipo.setValue('Entrata');

      expect(c.form.controls.modalitaPagamentoId.value).toBeNull();
      expect(nomi(c)).not.toContain('Bancomat Mario');
    });
  });

  it('propone uscita, data di oggi e modalità predefinita', () => {
    const c = crea();

    expect(c.form.controls.tipo.value).toBe('Uscita');
    expect(c.form.controls.data.value).toBe(oggiIso());
    expect(c.form.controls.modalitaPagamentoId.value).toBe(11);
  });

  it("Dettaglio sempre in chiaro: l'importo nascosto nell'elenco è leggibile e modificabile", async () => {
    const fixture = TestBed.createComponent(MovimentoModaleComponent);
    fixture.componentRef.setInput(
      'categorie',
      CATEGORIE.map((x) => (x.id === 2 ? { ...x, importoNascosto: true } : x)),
    );
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.componentRef.setInput('movimento', {
      id: 20,
      tipo: 'Entrata',
      data: '2027-01-27',
      importo: 2100,
      categoriaId: 2,
      categoriaNome: 'Stipendio',
      modalitaPagamentoId: 11,
      modalitaNome: 'Conto corrente',
      modalitaDestinazioneId: null,
      modalitaDestinazioneNome: null,
      creatoDaUtenteId: 1,
      creatoDaNome: 'Mario',
      descrizione: null,
      creatoIl: '',
      modificatoIl: '',
      importoNascosto: true,
    } satisfies Movimento);
    fixture.detectChanges();
    await fixture.whenStable();
    const c = fixture.componentInstance;
    const campo = (fixture.nativeElement as HTMLElement).querySelector('ion-input.importo') as HTMLIonInputElement;

    expect(c.form.controls.importo.value).toBe('2100,00');
    expect(campo.value).toBe('2100,00');
    expect(c.form.controls.importo.enabled).toBe(true);
    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('••••');
  });

  it('propone solo le categorie attive del tipo scelto', () => {
    const c = crea();

    expect(c.categorieProposte().map((x) => x.nome)).toEqual(['Spesa']);
    c.form.controls.tipo.setValue('Entrata');
    TestBed.tick();
    expect(c.categorieProposte().map((x) => x.nome)).toEqual(['Stipendio']);
  });

  it("salva l'importo scritto con la virgola", async () => {
    servizio.crea.mockResolvedValue({ id: 5 });
    const c = crea();
    c.form.patchValue({ importo: '1.250,50', categoriaId: 1, descrizione: '  spesa grande ' });

    await c.salva();

    expect(servizio.crea).toHaveBeenCalledWith(
      expect.objectContaining({
        tipo: 'Uscita',
        importo: 1250.5,
        categoriaId: 1,
        modalitaPagamentoId: 11,
        modalitaDestinazioneId: null,
        descrizione: 'spesa grande',
      }),
    );
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 5 }, 'salvato');
  });

  it('un giroconto richiede una destinazione diversa dall origine e non ha categoria', async () => {
    servizio.crea.mockResolvedValue({ id: 6 });
    const c = crea();
    c.form.patchValue({ importo: '100', categoriaId: 1 });
    c.form.controls.tipo.setValue('Giroconto');
    c.form.controls.modalitaDestinazioneId.setValue(11);

    await c.salva();
    expect(c.errore()).toContain('diverse');
    expect(servizio.crea).not.toHaveBeenCalled();

    c.form.controls.modalitaDestinazioneId.setValue(10);
    await c.salva();
    expect(servizio.crea).toHaveBeenCalledWith(
      expect.objectContaining({
        tipo: 'Giroconto',
        categoriaId: null,
        modalitaPagamentoId: 11,
        modalitaDestinazioneId: 10,
      }),
    );
  });

  it('non salva con importo non valido', async () => {
    const c = crea();
    c.form.patchValue({ importo: '0', categoriaId: 1 });

    await c.salva();

    expect(servizio.crea).not.toHaveBeenCalled();
  });

  describe('modalità abituale della categoria', () => {
    const CATEGORIE_ABITUALI = [
      categoria(1, 'Spesa alimentare', 'Uscita', true, 12),
      categoria(4, 'Svago', 'Uscita'),
      categoria(5, 'Benzina', 'Uscita', true, 13),
    ];
    const MODALITA_ABITUALI = [
      modalita(10, 'Contanti'),
      modalita(11, 'Conto corrente', true),
      modalita(12, 'Bancomat'),
      modalita(13, 'Carta scaduta', false, false),
    ];

    function creaCon(movimento?: Movimento) {
      const fixture = TestBed.createComponent(MovimentoModaleComponent);
      fixture.componentRef.setInput('categorie', CATEGORIE_ABITUALI);
      fixture.componentRef.setInput('modalita', MODALITA_ABITUALI);
      if (movimento) fixture.componentRef.setInput('movimento', movimento);
      fixture.detectChanges();
      return { fixture, c: fixture.componentInstance };
    }

    /** Scelta dell'utente: il select aggiorna il valore ed emette ionChange. */
    function scegliModalita(fixture: ReturnType<typeof creaCon>['fixture'], id: number): void {
      const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLIonSelectElement>(
        'ion-select.modalita-pagamento',
      )!;
      select.value = id;
      select.dispatchEvent(new CustomEvent('ionChange', { detail: { value: id } }));
    }

    it("scegliendo dall'elenco con ricerca propone modalità abituale", async () => {
      const elenco = { present: vi.fn(), onDidDismiss: vi.fn().mockResolvedValue({ data: 1, role: 'scelta' }) };
      modale.create.mockResolvedValue(elenco);
      const { fixture, c } = creaCon();

      (fixture.nativeElement as HTMLElement)
        .querySelector<HTMLElement>('ion-select[formcontrolname="categoriaId"]')!
        .click();

      await vi.waitFor(() => expect(c.form.controls.modalitaPagamentoId.value).toBe(12));
      expect(c.form.controls.categoriaId.value).toBe(1);
    });

    it('scegliendo una categoria con modalità abituale la propone', () => {
      const { c } = creaCon();
      expect(c.form.controls.modalitaPagamentoId.value).toBe(11);

      c.form.controls.categoriaId.setValue(1);

      expect(c.form.controls.modalitaPagamentoId.value).toBe(12);
    });

    it('passando a una categoria senza modalità abituale torna la predefinita', () => {
      const { c } = creaCon();
      c.form.controls.categoriaId.setValue(1);

      c.form.controls.categoriaId.setValue(4);

      expect(c.form.controls.modalitaPagamentoId.value).toBe(11);
    });

    it("la scelta manuale dell'utente prevale sulla categoria", () => {
      const { fixture, c } = creaCon();
      scegliModalita(fixture, 10);
      expect(c.form.controls.modalitaPagamentoId.value).toBe(10);

      c.form.controls.categoriaId.setValue(1);

      expect(c.form.controls.modalitaPagamentoId.value).toBe(10);
    });

    it('cambiando la categoria di un movimento esistente la modalità non cambia', () => {
      const { c } = creaCon({
        id: 3,
        tipo: 'Uscita',
        data: '2027-03-01',
        importo: 20,
        categoriaId: 4,
        categoriaNome: 'Svago',
        modalitaPagamentoId: 10,
        modalitaNome: 'Contanti',
        modalitaDestinazioneId: null,
        modalitaDestinazioneNome: null,
        creatoDaUtenteId: 1,
        creatoDaNome: 'Mario',
        descrizione: null,
        creatoIl: '',
        modificatoIl: '',
      });

      c.form.controls.categoriaId.setValue(1);

      expect(c.form.controls.modalitaPagamentoId.value).toBe(10);
    });

    it('se la modalità abituale è disattivata propone la predefinita', () => {
      const { c } = creaCon();

      c.form.controls.categoriaId.setValue(5);

      expect(c.form.controls.modalitaPagamentoId.value).toBe(11);
    });
  });

  describe('fornitore', () => {
    const fornitore = (id: number, nome: string, attiva = true): Fornitore => ({ id, nome, note: null, attiva });
    const FORNITORI = [fornitore(20, 'Esselunga'), fornitore(21, 'Lidl'), fornitore(22, 'Chiuso', false)];
    const CATEGORIE_FORNITORE = [
      categoria(1, 'Spesa alimentare', 'Uscita', true, null, 20),
      categoria(4, 'Svago', 'Uscita'),
      categoria(5, 'Ferramenta', 'Uscita', true, null, 22),
      categoria(2, 'Stipendio', 'Entrata'),
    ];
    const SALVATO: Movimento = {
      id: 3,
      tipo: 'Uscita',
      data: '2027-03-01',
      importo: 20,
      categoriaId: 4,
      categoriaNome: 'Svago',
      modalitaPagamentoId: 10,
      modalitaNome: 'Contanti',
      modalitaDestinazioneId: null,
      modalitaDestinazioneNome: null,
      fornitoreId: 22,
      fornitoreNome: 'Chiuso',
      creatoDaUtenteId: 1,
      creatoDaNome: 'Mario',
      descrizione: null,
      creatoIl: '',
      modificatoIl: '',
    };

    function creaF(movimento?: Movimento) {
      const fixture = TestBed.createComponent(MovimentoModaleComponent);
      fixture.componentRef.setInput('categorie', CATEGORIE_FORNITORE);
      fixture.componentRef.setInput('modalita', MODALITA);
      fixture.componentRef.setInput('fornitori', FORNITORI);
      if (movimento) fixture.componentRef.setInput('movimento', movimento);
      fixture.detectChanges();
      return { fixture, c: fixture.componentInstance };
    }

    /** Scelta dell'utente: il select aggiorna il valore ed emette ionChange. */
    function scegliFornitore(fixture: ReturnType<typeof creaF>['fixture'], id: number | null): void {
      const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLIonSelectElement>(
        'ion-select.fornitore',
      )!;
      fixture.componentInstance.form.controls.fornitoreId.setValue(id);
      select.dispatchEvent(new CustomEvent('ionChange', { detail: { value: id } }));
    }

    it('il nuovo movimento parte senza fornitore e propone solo quelli attivi', () => {
      const { fixture, c } = creaF();

      expect(c.form.controls.fornitoreId.value).toBeNull();
      const opzioni = Array.from(
        (fixture.nativeElement as HTMLElement).querySelectorAll('ion-select.fornitore ion-select-option'),
      ).map((o) => o.textContent?.trim());
      expect(opzioni).toEqual(['Nessuno', 'Esselunga', 'Lidl', '+ Nuovo…']);
    });

    it('Fornitore proposto dalla categoria', () => {
      const { c } = creaF();

      c.form.controls.categoriaId.setValue(1);

      expect(c.form.controls.fornitoreId.value).toBe(20);
    });

    it('Cambio categoria senza fornitore abituale: il fornitore torna vuoto', () => {
      const { c } = creaF();
      c.form.controls.categoriaId.setValue(1);

      c.form.controls.categoriaId.setValue(4);

      expect(c.form.controls.fornitoreId.value).toBeNull();
    });

    it('Fornitore scelto a mano: la categoria non lo cambia', () => {
      const { fixture, c } = creaF();
      scegliFornitore(fixture, 21);

      c.form.controls.categoriaId.setValue(1);

      expect(c.form.controls.fornitoreId.value).toBe(21);
    });

    it('Fornitore abituale disattivato: nessuna proposta', () => {
      const { c } = creaF();

      c.form.controls.categoriaId.setValue(5);

      expect(c.form.controls.fornitoreId.value).toBeNull();
    });

    it('Giroconto: il campo è nascosto e il movimento si salva senza fornitore', async () => {
      servizio.crea.mockResolvedValue({ id: 5 });
      const { fixture, c } = creaF();
      c.form.controls.categoriaId.setValue(1);
      expect(c.form.controls.fornitoreId.value).toBe(20);

      c.form.controls.tipo.setValue('Giroconto');
      TestBed.tick();
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('ion-select.fornitore')).toBeNull();
      expect(c.form.controls.fornitoreId.value).toBeNull();
      c.form.patchValue({ importo: '100', modalitaPagamentoId: 10, modalitaDestinazioneId: 11 });
      await c.salva();
      expect(servizio.crea).toHaveBeenCalledWith(expect.objectContaining({ tipo: 'Giroconto', fornitoreId: null }));
    });

    it('Modifica di un movimento esistente: cambiando categoria il fornitore non cambia', async () => {
      servizio.modifica.mockResolvedValue({ id: 3 });
      const { c } = creaF(SALVATO);

      expect(c.fornitoriProposti().map((f) => f.nome)).toEqual(['Esselunga', 'Lidl', 'Chiuso']);
      expect(c.form.controls.fornitoreId.value).toBe(22);
      c.form.controls.categoriaId.setValue(1);

      expect(c.form.controls.fornitoreId.value).toBe(22);
      expect(c.form.controls.modalitaPagamentoId.value).toBe(10);
      await c.salva();
      expect(servizio.modifica).toHaveBeenCalledWith(3, expect.objectContaining({ fornitoreId: 22 }));
    });

    it('invia il fornitore con il nuovo movimento', async () => {
      servizio.crea.mockResolvedValue({ id: 6 });
      const { c } = creaF();
      c.form.patchValue({ importo: '45,30', categoriaId: 1 });

      await c.salva();

      expect(servizio.crea).toHaveBeenCalledWith(expect.objectContaining({ categoriaId: 1, fornitoreId: 20 }));
    });

    it("Movimento registrato offline: la coda salva fornitoreId e il nome per l'elenco", async () => {
      onLine.mockReturnValue(false);
      const { c } = creaF();
      c.form.patchValue({ importo: '45,30', categoriaId: 1 });

      await c.salva();

      expect(coda.accoda).toHaveBeenCalledWith(
        7,
        expect.objectContaining({ fornitoreId: 20 }),
        expect.objectContaining({ categoriaNome: 'Spesa alimentare', fornitoreNome: 'Esselunga' }),
      );
    });

    it('un movimento in coda mantiene il fornitore scelto, senza nuove proposte', () => {
      onLine.mockReturnValue(false);
      const fixture = TestBed.createComponent(MovimentoModaleComponent);
      fixture.componentRef.setInput('categorie', CATEGORIE_FORNITORE);
      fixture.componentRef.setInput('modalita', MODALITA);
      fixture.componentRef.setInput('fornitori', FORNITORI);
      fixture.componentRef.setInput('inCoda', {
        chiaveClient: 'k-2',
        abitazioneId: 7,
        tipo: 'creaMovimento',
        richiesta: {
          tipo: 'Uscita',
          data: '2027-01-10',
          importo: 45.3,
          categoriaId: 4,
          modalitaPagamentoId: 10,
          modalitaDestinazioneId: null,
          fornitoreId: 21,
          descrizione: null,
          chiaveClient: 'k-2',
        },
        anteprima: {
          categoriaNome: 'Svago',
          modalitaNome: 'Contanti',
          modalitaDestinazioneNome: null,
          abitazioneNome: 'Casa',
        },
        stato: 'DaCorreggere',
        tentativi: 1,
        creatoIl: '2027-01-10T10:00:00Z',
      });
      fixture.detectChanges();
      const c = fixture.componentInstance;
      expect(c.form.controls.fornitoreId.value).toBe(21);

      c.form.controls.categoriaId.setValue(1);

      expect(c.form.controls.fornitoreId.value).toBe(21);
    });
  });

  describe('ripartizione delle spese', () => {
    const RIPARTIZIONE: ImpostazioniRipartizione = {
      attiva: true,
      dal: '2027-01-01',
      quote: [
        { utenteId: 1, nome: 'Mario', peso: 1, percentuale: 50 },
        { utenteId: 2, nome: 'Anna', peso: 1, percentuale: 50 },
      ],
    };
    const cartaAnna: ModalitaPagamento = { ...modalita(12, 'Carta Anna'), tipo: 'Carta', titolareUtenteId: 2 };
    const cartaMario: ModalitaPagamento = { ...modalita(13, 'Carta Mario'), tipo: 'Carta', titolareUtenteId: 1 };
    // Senza titolare, collegate a "Conto Anna" (unica intestataria) e a "Conto famiglia" (cointestato).
    const bonifico: ModalitaPagamento = {
      ...modalita(14, 'Bonifico'),
      contoId: 5,
      intestatarioUnicoContoId: 2,
      utilizzabilePerEntrate: true,
    };
    const bonificoFamiglia: ModalitaPagamento = { ...modalita(15, 'Bonifico famiglia'), contoId: 6 };
    const bancomatAnna: ModalitaPagamento = {
      ...modalita(16, 'Bancomat Anna'),
      tipo: 'Carta',
      titolareUtenteId: 2,
      contoId: 6,
    };
    const MODALITA_RIP = [...MODALITA, cartaAnna, cartaMario, bonifico, bonificoFamiglia, bancomatAnna];

    function creaRip(ripartizione: ImpostazioniRipartizione | null = RIPARTIZIONE, movimento?: Movimento) {
      const fixture = TestBed.createComponent(MovimentoModaleComponent);
      fixture.componentRef.setInput('categorie', CATEGORIE);
      fixture.componentRef.setInput('modalita', MODALITA_RIP);
      fixture.componentRef.setInput('ripartizione', ripartizione);
      if (movimento) fixture.componentRef.setInput('movimento', movimento);
      fixture.detectChanges();
      return { fixture, c: fixture.componentInstance };
    }

    const testo = (fixture: { nativeElement: HTMLElement }) => fixture.nativeElement.textContent ?? '';

    it('Proposta del pagatore nel modulo', () => {
      const { fixture, c } = creaRip();
      expect(c.form.controls.pagatoDa.value).toBe(0); // Conto corrente: nessun titolare → soldi comuni

      c.form.controls.modalitaPagamentoId.setValue(12);
      expect(c.form.controls.pagatoDa.value).toBe(2);

      // Scelta a mano: la modalità non la cambia più.
      const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLIonSelectElement>(
        'ion-select.pagato-da',
      )!;
      c.form.controls.pagatoDa.setValue(1);
      select.dispatchEvent(new CustomEvent('ionChange', { detail: { value: 1 } }));
      c.form.controls.modalitaPagamentoId.setValue(12);
      expect(c.form.controls.pagatoDa.value).toBe(1);
    });

    // Stessi casi di MovimentiRipartitiTests (backend) per il conto collegato alla modalità.
    it('Modalità senza titolare: propone l’unico intestatario del conto, mai i cointestatari; il titolare prevale', () => {
      const { c } = creaRip();

      c.form.controls.modalitaPagamentoId.setValue(14);
      expect(c.form.controls.pagatoDa.value).toBe(2);

      c.form.controls.modalitaPagamentoId.setValue(15);
      expect(c.form.controls.pagatoDa.value).toBe(0);

      c.form.controls.modalitaPagamentoId.setValue(16);
      expect(c.form.controls.pagatoDa.value).toBe(2);
    });

    it('invia il pagatore e la divisione scelti', async () => {
      servizio.crea.mockResolvedValue({ id: 7 });
      const { c } = creaRip();
      c.form.patchValue({ importo: '60', categoriaId: 1, modalitaPagamentoId: 12 });
      c.form.controls.divisione.setValue('Personale');

      await c.salva();

      expect(servizio.crea).toHaveBeenCalledWith(
        expect.objectContaining({ pagatoDa: { utenteId: 2 }, divisione: 'Personale' }),
      );
      expect(servizio.crea.mock.calls[0][0]).not.toHaveProperty('quote');
    });

    it('i soldi comuni viaggiano come pagatore nullo, senza divisione', async () => {
      servizio.crea.mockResolvedValue({ id: 8 });
      const { c } = creaRip();
      c.form.patchValue({ importo: '60', categoriaId: 1 });

      await c.salva();

      const richiesta = servizio.crea.mock.calls[0][0];
      expect(richiesta.pagatoDa).toEqual({ utenteId: null });
      expect(richiesta).not.toHaveProperty('divisione');
    });

    it('Divisione personalizzata nel modulo', async () => {
      servizio.crea.mockResolvedValue({ id: 9 });
      const { fixture, c } = creaRip();
      c.form.patchValue({ importo: '80', categoriaId: 1, modalitaPagamentoId: 13 });
      c.form.controls.divisione.setValue('Personalizzata');
      c.quote.controls['1'].setValue('50');
      fixture.detectChanges();

      expect(c.residuo()).toBe(3000);
      expect(testo(fixture)).toContain('Da assegnare');
      expect(c.divisioneIncompleta()).toBe(true);
      await c.salva();
      expect(servizio.crea).not.toHaveBeenCalled();

      c.dividiIlResto();
      fixture.detectChanges();
      expect(c.quote.controls['2'].value).toBe('30,00');
      expect(c.residuo()).toBe(0);

      await c.salva();
      expect(servizio.crea).toHaveBeenCalledWith(
        expect.objectContaining({
          pagatoDa: { utenteId: 1 },
          divisione: 'Personalizzata',
          quote: [
            { utenteId: 1, importo: 50 },
            { utenteId: 2, importo: 30 },
          ],
        }),
      );
    });

    it('Ripartizione disattivata', async () => {
      servizio.crea.mockResolvedValue({ id: 10 });
      const { fixture, c } = creaRip({ ...RIPARTIZIONE, attiva: false });
      c.form.patchValue({ importo: '60', categoriaId: 1, modalitaPagamentoId: 12 });
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('ion-select.pagato-da')).toBeNull();
      expect(testo(fixture)).not.toContain('Dividi');
      await c.salva();
      expect(servizio.crea.mock.calls[0][0]).not.toHaveProperty('pagatoDa');
    });

    it("per un'entrata non mostra Pagato da e Dividi", () => {
      const { fixture, c } = creaRip();
      c.form.controls.tipo.setValue('Entrata');
      TestBed.tick();
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('ion-select.pagato-da')).toBeNull();
    });

    it('in modifica riprende pagatore, divisione e quote salvati', () => {
      const { c } = creaRip(RIPARTIZIONE, {
        id: 3,
        tipo: 'Uscita',
        data: '2027-03-01',
        importo: 80,
        categoriaId: 1,
        categoriaNome: 'Spesa',
        modalitaPagamentoId: 12,
        modalitaNome: 'Carta Anna',
        modalitaDestinazioneId: null,
        modalitaDestinazioneNome: null,
        creatoDaUtenteId: 1,
        creatoDaNome: 'Mario',
        descrizione: null,
        creatoIl: '',
        modificatoIl: '',
        pagatoDaUtenteId: 1,
        pagatoDaNome: 'Mario',
        divisione: 'Personalizzata',
        quote: [
          { utenteId: 1, nome: 'Mario', importo: 50 },
          { utenteId: 2, nome: 'Anna', importo: 30 },
        ],
      });

      expect(c.form.controls.pagatoDa.value).toBe(1);
      expect(c.form.controls.divisione.value).toBe('Personalizzata');
      expect(c.quote.controls['2'].value).toBe('30,00');
      expect(c.residuo()).toBe(0);
    });
  });

  it('ricerca attiva solo sui campi di anagrafica', () => {
    const fixture = TestBed.createComponent(MovimentoModaleComponent);
    fixture.componentRef.setInput('categorie', CATEGORIE);
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.detectChanges();

    expect(campiConRicerca(fixture)).toEqual(['categoriaId', 'modalitaPagamentoId', 'fornitoreId']);

    fixture.componentInstance.form.controls.tipo.setValue('Giroconto');
    fixture.detectChanges();
    expect(campiConRicerca(fixture)).toEqual(['modalitaPagamentoId', 'modalitaDestinazioneId']);
  });
});
