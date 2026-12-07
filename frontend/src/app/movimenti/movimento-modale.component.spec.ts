import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Categoria, ModalitaPagamento } from '../core/modelli';

import { oggiIso } from './importi';
import { MovimentiService } from './movimenti.service';
import { MovimentoModaleComponent } from './movimento-modale.component';

const categoria = (id: number, nome: string, tipo: 'Entrata' | 'Uscita', attiva = true): Categoria => ({
  id,
  nome,
  tipo,
  icona: null,
  colore: null,
  ordine: id,
  diSistema: false,
  attiva,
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
});
