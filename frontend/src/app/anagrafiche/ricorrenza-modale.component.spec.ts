import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Categoria, ModalitaPagamento, Ricorrenza } from '../core/modelli';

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
  soglie: [],
});

const modalita = (id: number, nome: string, predefinita = false): ModalitaPagamento => ({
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
  attiva: true,
});

const CATEGORIE = [categoria(1, 'Casa', 'Uscita'), categoria(2, 'Stipendio', 'Entrata')];
const MODALITA = [modalita(10, 'Contanti'), modalita(11, 'Conto corrente', true)];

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
    });

    expect(c.form.controls.fine.value).toBe('Numero');
    expect(c.form.controls.importo.value).toBe('120,00');
    expect(c.form.controls.modalitaPagamentoId.value).toBe(10);
  });
});
