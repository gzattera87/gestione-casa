import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Utenza } from '../core/modelli';

import { BollettaModaleComponent } from './bolletta-modale.component';
import { BolletteService } from './bollette.service';

const utenza = (
  id: number,
  nome: string,
  tipo: Utenza['tipo'],
  unitaMisura: Utenza['unitaMisura'],
  attiva = true,
): Utenza => ({
  id,
  nome,
  tipo,
  fornitoreId: null,
  fornitoreNome: null,
  codiceFornitura: null,
  unitaMisura,
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  attiva,
  pagamentoAutomatico: false,
});

const UTENZE = [
  utenza(1, 'Luce casa', 'Luce', 'kWh'),
  utenza(2, 'Fibra', 'Internet', 'Nessuna'),
  utenza(3, 'Vecchia luce', 'Luce', 'kWh', false),
];

describe('BollettaModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [BollettaModaleComponent],
      providers: [
        { provide: BolletteService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea() {
    const fixture = TestBed.createComponent(BollettaModaleComponent);
    fixture.componentRef.setInput('utenze', UTENZE);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it("Indicazione nell'elenco: nel dettaglio di una bolletta generata compare \"Da ricorrenza: <nome>\"", () => {
    const fixture = TestBed.createComponent(BollettaModaleComponent);
    fixture.componentRef.setInput('utenze', UTENZE);
    fixture.componentRef.setInput('bolletta', {
      id: 9,
      utenzaId: UTENZE[1].id,
      numeroDocumento: null,
      dataEmissione: null,
      periodoDal: '2027-02-01',
      periodoAl: '2027-02-28',
      consumo: null,
      importo: 29.9,
      dataScadenza: '2027-02-01',
      dataPagamento: null,
      note: null,
      movimentoRicorrenteId: 4,
      movimentoRicorrenteNome: 'Internet',
    } as never);
    fixture.detectChanges();

    const nota = fixture.nativeElement.querySelector('.da-ricorrenza') as HTMLElement | null;
    expect(nota?.textContent).toContain('Da ricorrenza: Internet');
  });

  it('propone solo le utenze attive', () => {
    expect(
      crea()
        .utenzeProposte()
        .map((u) => u.nome),
    ).toEqual(['Luce casa', 'Fibra']);
  });

  it("calcola il costo unitario mentre si scrive, con l'unità dell'utenza", () => {
    const c = crea();
    c.form.patchValue({ utenzaId: 1, importo: '118,60', consumo: '420' });

    expect(c.unita()).toBe('kWh');
    expect(c.costoUnitario()).toBe(0.2824);

    c.form.patchValue({ consumo: '' });
    expect(c.costoUnitario()).toBeNull();
  });

  it('per le utenze a canone non chiede il consumo', () => {
    const c = crea();
    c.form.patchValue({ utenzaId: 2 });

    expect(c.unita()).toBe('');
  });

  it('salva un conguaglio a credito con importo negativo', async () => {
    servizio.crea.mockResolvedValue({ id: 9, avvisi: [] });
    const c = crea();
    c.form.patchValue({
      utenzaId: 1,
      importo: '-35,20',
      consumo: '420',
      periodoDal: '2026-11-01',
      periodoAl: '2026-12-31',
      dataScadenza: '2027-01-20',
      numeroDocumento: '  ',
    });

    expect(c.aCredito()).toBe(true);
    await c.salva();

    expect(servizio.crea).toHaveBeenCalledWith(
      expect.objectContaining({ utenzaId: 1, importo: -35.2, consumo: 420, numeroDocumento: null }),
    );
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 9, avvisi: [] }, 'salvata');
  });

  it('non salva con il periodo rovesciato', async () => {
    const c = crea();
    c.form.patchValue({
      utenzaId: 1,
      importo: '10',
      periodoDal: '2026-12-31',
      periodoAl: '2026-11-01',
      dataScadenza: '2027-01-20',
    });

    await c.salva();

    expect(c.errore()).toContain('periodo');
    expect(servizio.crea).not.toHaveBeenCalled();
  });
});
