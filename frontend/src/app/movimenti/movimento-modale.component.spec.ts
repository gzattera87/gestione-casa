import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Categoria, ImpostazioniRipartizione, ModalitaPagamento, Movimento } from '../core/modelli';

import { oggiIso } from './importi';
import { MovimentiService } from './movimenti.service';
import { MovimentoModaleComponent } from './movimento-modale.component';

const categoria = (
  id: number,
  nome: string,
  tipo: 'Entrata' | 'Uscita',
  attiva = true,
  modalitaPagamentoId: number | null = null,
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
  soglie: [],
});

const modalita = (id: number, nome: string, predefinita = false, attiva = true): ModalitaPagamento => ({
  id,
  nome,
  tipo: 'Conto',
  titolareUtenteId: null,
  titolareNome: null,
  contoAddebitoId: null,
  saldoIniziale: 0,
  dataSaldoIniziale: null,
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
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [MovimentoModaleComponent],
      providers: [
        { provide: MovimentiService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea() {
    const fixture = TestBed.createComponent(MovimentoModaleComponent);
    fixture.componentRef.setInput('categorie', CATEGORIE);
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it('propone uscita, data di oggi e modalità predefinita', () => {
    const c = crea();

    expect(c.form.controls.tipo.value).toBe('Uscita');
    expect(c.form.controls.data.value).toBe(oggiIso());
    expect(c.form.controls.modalitaPagamentoId.value).toBe(11);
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
    const MODALITA_RIP = [...MODALITA, cartaAnna, cartaMario];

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
});
