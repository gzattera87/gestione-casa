import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Categoria, Fornitore, ModalitaPagamento, Ricorrenza, Utenza } from '../core/modelli';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { RicorrenzaModaleComponent } from './ricorrenza-modale.component';
import { RicorrenzeService } from './ricorrenze.service';

const categoria = (id: number, nome: string, tipo: 'Entrata' | 'Uscita'): Categoria => ({
  id,
  nome,
  tipo,
  icona: null,
  colore: null,
  ordine: id,
  diSistema: false,
  attiva: true,
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  fornitoreId: null,
  fornitoreNome: null,
  soglie: [],
  importoNascosto: false,
});

const modalita = (id: number, nome: string, predefinita = false): ModalitaPagamento => ({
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
  attiva: true,
});

const CATEGORIE = [categoria(1, 'Casa', 'Uscita'), categoria(2, 'Stipendio', 'Entrata')];
const MODALITA = [modalita(10, 'Contanti'), modalita(11, 'Conto corrente', true)];
const FORNITORI: Fornitore[] = [
  { id: 20, nome: 'FitClub', note: null, attiva: true },
  { id: 21, nome: 'Vecchia palestra', note: null, attiva: false },
];
const utenza = (id: number, nome: string, pagamentoAutomatico: boolean, attiva = true): Utenza => ({
  id,
  nome,
  tipo: 'Internet',
  fornitoreId: null,
  fornitoreNome: null,
  codiceFornitura: null,
  unitaMisura: 'Nessuna',
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  attiva,
  pagamentoAutomatico,
});
const UTENZE = [
  utenza(30, 'Fibra casa', false),
  utenza(31, 'Telefono', true),
  utenza(32, 'Vecchia fibra', false, false),
];

describe('RicorrenzaModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [RicorrenzaModaleComponent],
      providers: [
        { provide: RicorrenzeService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(ricorrenza: Ricorrenza | null = null) {
    const fixture = TestBed.createComponent(RicorrenzaModaleComponent);
    fixture.componentRef.setInput('categorie', CATEGORIE);
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.componentRef.setInput('fornitori', FORNITORI);
    fixture.componentRef.setInput('utenze', UTENZE);
    fixture.componentRef.setInput('ricorrenza', ricorrenza);
    fixture.detectChanges();
    return { fixture, c: fixture.componentInstance };
  }

  it('anteprima: mostra le prossime 3 date mentre si compila la ripetizione', () => {
    const { fixture, c } = crea();

    c.form.patchValue({ frequenza: 'Mensile', intervallo: 1, dataInizio: '2027-01-31' });
    fixture.detectChanges();

    expect(c.anteprima()).toEqual(['31/01/2027', '28/02/2027', '31/03/2027']);
    const date = Array.from(fixture.nativeElement.querySelectorAll('.data-prevista')).map((e) =>
      (e as HTMLElement).textContent?.trim(),
    );
    expect(date).toEqual(['31/01/2027', '28/02/2027', '31/03/2027']);
    expect(c.ripetizione()).toBe('ogni mese il 31');
  });

  it("l'anteprima rispetta il numero di occorrenze", () => {
    const { c } = crea();

    c.form.patchValue({ dataInizio: '2027-02-15', fine: 'Numero', numeroOccorrenze: 2 });

    expect(c.anteprima()).toEqual(['15/02/2027', '15/03/2027']);
  });

  it('il cambio di tipo in giroconto mostra la destinazione e toglie la categoria', () => {
    const { fixture, c } = crea();
    c.form.controls.categoriaId.setValue(1);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.destinazione')).toBeNull();

    c.form.controls.tipo.setValue('Giroconto');
    fixture.detectChanges();

    expect(c.giroconto()).toBe(true);
    expect(fixture.nativeElement.querySelector('.destinazione')).not.toBeNull();
    expect(c.form.controls.categoriaId.value).toBeNull();
  });

  it('propone la modalità predefinita e salva la richiesta completa', async () => {
    const { c } = crea();
    servizio.crea.mockResolvedValue({ id: 5 });
    expect(c.form.controls.modalitaPagamentoId.value).toBe(11);

    c.form.patchValue({
      nome: ' Affitto ',
      importo: '750',
      categoriaId: 1,
      frequenza: 'Mensile',
      intervallo: 1,
      dataInizio: '2027-01-05',
    });
    await c.salva();

    expect(servizio.crea).toHaveBeenCalledWith({
      nome: 'Affitto',
      tipo: 'Uscita',
      importo: 750,
      categoriaId: 1,
      modalitaPagamentoId: 11,
      modalitaDestinazioneId: null,
      fornitoreId: null,
      utenzaId: null,
      descrizione: null,
      frequenza: 'Mensile',
      intervallo: 1,
      dataInizio: '2027-01-05',
      dataFine: null,
      numeroOccorrenze: null,
    });
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 5 }, 'salvato');
  });

  it('non salva senza categoria né con una data di fine prima dell’inizio', async () => {
    const { c } = crea();
    c.form.patchValue({ nome: 'Affitto', importo: '750', dataInizio: '2027-01-05' });

    await c.salva();
    expect(c.errore()).toBe('Scegli la categoria.');

    c.form.patchValue({ categoriaId: 1, fine: 'Data', dataFine: '2026-12-31' });
    await c.salva();
    expect(c.errore()).toContain('data di fine');
    expect(servizio.crea).not.toHaveBeenCalled();
  });

  it('in modifica carica la ricorrenza con la fine per numero', () => {
    const { c } = crea({
      id: 4,
      nome: 'Rata divano',
      tipo: 'Uscita',
      importo: 120,
      categoriaId: 1,
      categoriaNome: 'Casa',
      modalitaPagamentoId: 10,
      modalitaNome: 'Contanti',
      modalitaDestinazioneId: null,
      modalitaDestinazioneNome: null,
      descrizione: null,
      frequenza: 'Mensile',
      intervallo: 1,
      dataInizio: '2027-02-15',
      dataFine: null,
      numeroOccorrenze: 12,
      attiva: true,
      conclusa: false,
      prossimaData: '2027-02-15',
      prossimeDate: ['2027-02-15'],
      occorrenzeGenerate: 0,
      arretrati: 0,
      fornitoreId: null,
      fornitoreNome: null,
      utenzaId: null,
      utenzaNome: null,
    });

    expect(c.form.controls.fine.value).toBe('Numero');
    expect(c.form.controls.importo.value).toBe('120,00');
    expect(c.form.controls.modalitaPagamentoId.value).toBe(10);
  });

  describe('fornitore e utenza collegata', () => {
    const testo = (el: Element | null) => el?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

    it('salva il fornitore della ricorrenza, proposto tra gli attivi', async () => {
      const { fixture, c } = crea();
      servizio.crea.mockResolvedValue({ id: 6 });
      const opzioni = Array.from(fixture.nativeElement.querySelectorAll('ion-select.fornitore ion-select-option')).map(
        (o) => testo(o as Element),
      );
      expect(opzioni).toEqual(['Nessuno', 'FitClub', '+ Nuovo…']);

      c.form.patchValue({ nome: 'Palestra', importo: '40', categoriaId: 1, fornitoreId: 20, dataInizio: '2027-01-01' });
      await c.salva();

      expect(servizio.crea).toHaveBeenCalledWith(expect.objectContaining({ fornitoreId: 20, utenzaId: null }));
    });

    it("Modulo della ricorrenza: scegliendo un'utenza nasconde categoria e fornitore e dice che le bollette saranno da pagare", async () => {
      const { fixture, c } = crea();
      servizio.crea.mockResolvedValue({ id: 7 });
      c.form.patchValue({ categoriaId: 1, fornitoreId: 20 });

      c.form.controls.utenzaId.setValue(30);
      fixture.detectChanges();

      const el = fixture.nativeElement as HTMLElement;
      expect(el.querySelector('ion-select[formcontrolname="categoriaId"]')).toBeNull();
      expect(el.querySelector('ion-select.fornitore')).toBeNull();
      expect(testo(el.querySelector('.nota-bollette'))).toContain('bolletta di Fibra casa da pagare');

      c.form.patchValue({ nome: 'Internet', importo: '29,90', dataInizio: '2027-02-01' });
      await c.salva();
      expect(c.errore()).toBeNull();
      expect(servizio.crea).toHaveBeenCalledWith(
        expect.objectContaining({ tipo: 'Uscita', categoriaId: null, fornitoreId: null, utenzaId: 30 }),
      );
    });

    it("con il pagamento automatico dell'utenza le bollette risultano già pagate", () => {
      const { fixture, c } = crea();

      c.form.controls.utenzaId.setValue(31);
      fixture.detectChanges();

      expect(testo(fixture.nativeElement.querySelector('.nota-bollette'))).toContain('già pagata');
    });

    it('il collegamento è solo per le uscite e propone le utenze attive', () => {
      const { fixture, c } = crea();
      const opzioni = Array.from(fixture.nativeElement.querySelectorAll('ion-select.utenza ion-select-option')).map(
        (o) => testo(o as Element),
      );
      expect(opzioni).toEqual(['Nessuna', 'Fibra casa', 'Telefono']);
      c.form.controls.utenzaId.setValue(30);

      c.form.controls.tipo.setValue('Entrata');
      fixture.detectChanges();

      expect(c.form.controls.utenzaId.value).toBeNull();
      expect(fixture.nativeElement.querySelector('ion-select.utenza')).toBeNull();
      expect(fixture.nativeElement.querySelector('ion-select[formcontrolname="categoriaId"]')).not.toBeNull();
    });

    it("in modifica riprende l'utenza collegata anche se disattivata", () => {
      const { c } = crea({
        id: 8,
        nome: 'Internet',
        tipo: 'Uscita',
        importo: 29.9,
        categoriaId: null,
        categoriaNome: null,
        modalitaPagamentoId: 11,
        modalitaNome: 'Conto corrente',
        modalitaDestinazioneId: null,
        modalitaDestinazioneNome: null,
        descrizione: null,
        frequenza: 'Mensile',
        intervallo: 1,
        dataInizio: '2027-02-01',
        dataFine: null,
        numeroOccorrenze: null,
        attiva: true,
        conclusa: false,
        prossimaData: '2027-03-01',
        prossimeDate: ['2027-03-01'],
        occorrenzeGenerate: 1,
        arretrati: 0,
        fornitoreId: null,
        fornitoreNome: null,
        utenzaId: 32,
        utenzaNome: 'Vecchia fibra',
      });

      expect(c.form.controls.utenzaId.value).toBe(32);
      expect(c.utenzeProposte().map((u) => u.nome)).toEqual(['Fibra casa', 'Telefono', 'Vecchia fibra']);
      expect(c.collegata()).toBe(true);
    });
  });

  it('ricerca attiva solo sui campi di anagrafica', () => {
    const { fixture, c } = crea();

    expect(campiConRicerca(fixture)).toEqual(['utenzaId', 'categoriaId', 'fornitoreId', 'modalitaPagamentoId']);

    c.form.controls.tipo.setValue('Giroconto');
    fixture.detectChanges();
    expect(campiConRicerca(fixture)).toContain('modalitaDestinazioneId');
  });
});
