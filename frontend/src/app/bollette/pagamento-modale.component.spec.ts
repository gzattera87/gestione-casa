import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Bolletta, ModalitaPagamento } from '../core/modelli';
import { oggiIso } from '../movimenti/importi';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { BolletteService } from './bollette.service';
import { PagamentoModaleComponent } from './pagamento-modale.component';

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

const MODALITA = [
  modalita(10, 'Contanti', true),
  modalita(11, 'Conto corrente'),
  modalita(12, 'Vecchio conto', false, false),
];
const BOLLETTA = { id: 5, utenzaNome: 'Luce casa', importo: 118.6, aCredito: false } as Bolletta;

describe('PagamentoModaleComponent', () => {
  const servizio = { paga: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [PagamentoModaleComponent],
      providers: [
        { provide: BolletteService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(abitualeId: number | null, categoriaId: number | null = null) {
    const fixture = TestBed.createComponent(PagamentoModaleComponent);
    fixture.componentRef.setInput('bolletta', BOLLETTA);
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.componentRef.setInput('modalitaAbitualeId', abitualeId);
    fixture.componentRef.setInput('modalitaCategoriaId', categoriaId);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it("propone la modalità abituale dell'utenza e la data di oggi", () => {
    const c = crea(11);

    expect(c.form.controls.data.value).toBe(oggiIso());
    expect(c.form.controls.modalitaPagamentoId.value).toBe(11);
  });

  it('senza abituale (o se disattivata) propone la predefinita', () => {
    expect(crea(null).form.controls.modalitaPagamentoId.value).toBe(10);
    expect(crea(12).form.controls.modalitaPagamentoId.value).toBe(10);
  });

  it("senza abituale dell'utenza propone quella della categoria, se attiva", () => {
    expect(crea(null, 11).form.controls.modalitaPagamentoId.value).toBe(11);
    // L'abituale dell'utenza ha la precedenza sulla categoria.
    expect(crea(10, 11).form.controls.modalitaPagamentoId.value).toBe(10);
    // Abituale della categoria disattivata: la predefinita.
    expect(crea(null, 12).form.controls.modalitaPagamentoId.value).toBe(10);
  });

  it('conferma il pagamento e chiude con ruolo pagata', async () => {
    servizio.paga.mockResolvedValue({ id: 5, stato: 'Pagata' });
    const c = crea(11);
    c.form.patchValue({ data: '2027-01-18' });

    await c.conferma();

    expect(servizio.paga).toHaveBeenCalledWith(5, { data: '2027-01-18', modalitaPagamentoId: 11 });
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 5, stato: 'Pagata' }, 'pagata');
  });

  describe('importo registrato', () => {
    const nota = (b: Partial<Bolletta>) => {
      const fixture = TestBed.createComponent(PagamentoModaleComponent);
      fixture.componentRef.setInput('bolletta', { ...BOLLETTA, ...b });
      fixture.componentRef.setInput('modalita', MODALITA);
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelector('.importo-registrato')?.textContent ?? null;
    };

    it('con quota di conguaglio mostra l’importo senza la quota', () => {
      expect(nota({ importo: 300, quotaConguaglio: 120, conguaglio: true })).toContain('€180.00');
    });

    it('senza quota, con quota negativa o a credito non mostra nulla', () => {
      expect(nota({ importo: 240, conguaglio: true })).toBeNull();
      expect(nota({ importo: 80, quotaConguaglio: -30, conguaglio: true })).toBeNull();
      expect(nota({ importo: -20, aCredito: true, conguaglio: true })).toBeNull();
      expect(nota({ importo: 100, quotaConguaglio: 120, conguaglio: true })).toBeNull();
    });
  });

  it('ricerca attiva solo sui campi di anagrafica', () => {
    const fixture = TestBed.createComponent(PagamentoModaleComponent);
    fixture.componentRef.setInput('bolletta', BOLLETTA);
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.detectChanges();

    expect(campiConRicerca(fixture)).toEqual(['modalitaPagamentoId']);
  });
});
