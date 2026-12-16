import { HttpErrorResponse } from '@angular/common/http';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Categoria, ModalitaPagamento, VoceDareAvere } from '../core/modelli';
import { oggiIso } from '../movimenti/importi';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { DareAvereService } from './dare-avere.service';
import { SaldoModaleComponent } from './saldo-modale.component';

const modalita = (id: number, nome: string, extra: Partial<ModalitaPagamento> = {}): ModalitaPagamento => ({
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
  predefinita: false,
  attiva: true,
  ...extra,
});

const MODALITA = [
  modalita(10, 'Contanti', { predefinita: true }),
  modalita(11, 'Satispay'),
  modalita(12, 'Vecchio conto', { attiva: false }),
  modalita(13, 'Bonifico Mario', { utilizzabilePerEntrate: false }),
];

const categoria = (modalitaPagamentoId: number | null): Categoria =>
  ({ id: 3, nome: 'Prestiti', attiva: true, modalitaPagamentoId }) as Categoria;

const voce = (tipo: 'Debito' | 'Credito') => ({ id: 5, tipo, controparte: 'Paolo', importo: 50 }) as VoceDareAvere;

describe('SaldoModaleComponent', () => {
  const servizio = { salda: vi.fn(), saldaGruppo: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [SaldoModaleComponent],
      providers: [
        provideRouter([]),
        { provide: DareAvereService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(
    categoriaConfigurata: Categoria | null,
    tipo: 'Debito' | 'Credito' = 'Debito',
    amministratore = false,
  ): ComponentFixture<SaldoModaleComponent> {
    const fixture = TestBed.createComponent(SaldoModaleComponent);
    fixture.componentRef.setInput('voci', [voce(tipo)]);
    fixture.componentRef.setInput('categoria', categoriaConfigurata);
    fixture.componentRef.setInput('modalita', MODALITA);
    fixture.componentRef.setInput('amministratore', amministratore);
    fixture.componentRef.setInput('abitazioneId', 7);
    fixture.detectChanges();
    return fixture;
  }

  const proposta = (f: ComponentFixture<SaldoModaleComponent>) =>
    f.componentInstance.form.controls.modalitaPagamentoId.value;

  it('propone la data di oggi e la modalità abituale della categoria, altrimenti la predefinita', () => {
    const fixture = crea(categoria(11));
    expect(fixture.componentInstance.form.controls.data.value).toBe(oggiIso());
    expect(proposta(fixture)).toBe(11);

    expect(proposta(crea(categoria(null)))).toBe(10);
    // Abituale disattivata: la predefinita.
    expect(proposta(crea(categoria(12)))).toBe(10);
  });

  it('per un credito non propone le modalità di un altro membro', () => {
    const fixture = crea(categoria(13), 'Credito');

    expect(proposta(fixture)).toBe(10);
    expect(fixture.componentInstance.modalitaProposte().map((m) => m.id)).toEqual([10, 11]);
    // Per pagare un debito invece sì.
    expect(proposta(crea(categoria(13)))).toBe(13);
  });

  it('salda e chiude con ruolo saldata', async () => {
    servizio.salda.mockResolvedValue({ id: 5, saldata: true });
    const c = crea(categoria(11)).componentInstance;
    c.form.patchValue({ data: '2027-02-10' });

    await c.conferma();

    expect(servizio.salda).toHaveBeenCalledWith(5, { data: '2027-02-10', modalitaPagamentoId: 11 });
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 5, saldata: true }, 'saldata');
  });

  it('con più voci riepiloga elenco e totale e salda il gruppo', async () => {
    const esito = { voci: [], avvisiSoglia: [] };
    servizio.saldaGruppo.mockResolvedValue(esito);
    const fixture = crea(categoria(11));
    fixture.componentRef.setInput('voci', [voce('Debito'), { ...voce('Debito'), id: 6, importo: 20.1 }]);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelectorAll('.riepilogo')).toHaveLength(2);
    expect(el.querySelector('.totale')?.textContent).toContain('70.10');
    fixture.componentInstance.form.patchValue({ data: '2027-02-10' });
    await fixture.componentInstance.conferma();

    expect(servizio.salda).not.toHaveBeenCalled();
    expect(servizio.saldaGruppo).toHaveBeenCalledWith({
      data: '2027-02-10',
      modalitaPagamentoId: 11,
      vociIds: [5, 6],
    });
    expect(modale.dismiss).toHaveBeenCalledWith(esito, 'saldata');
  });

  it("senza categoria mostra l'avviso invece del modulo, con il collegamento solo per l'Amministratore", async () => {
    const membro = crea(null).nativeElement as HTMLElement;
    expect(membro.querySelector('.non-configurata')?.textContent).toContain('categoria per i debiti');
    expect(membro.querySelector('form')).toBeNull();
    expect(membro.querySelector('.configura')).toBeNull();

    const admin = crea(null, 'Credito', true);
    expect((admin.nativeElement as HTMLElement).querySelector('.configura')).not.toBeNull();
    const naviga = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    await admin.componentInstance.configura();

    expect(naviga).toHaveBeenCalledWith('/tabs/impostazioni/abitazioni/7/dare-avere');
  });

  it('mostra il messaggio del server per un 409', async () => {
    const detail =
      'La categoria per i debiti non è configurata o è disattivata: impostala nelle impostazioni dare/avere.';
    servizio.salda.mockRejectedValue(new HttpErrorResponse({ status: 409, error: { detail } }));
    const fixture = crea(categoria(11));

    await fixture.componentInstance.conferma();
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain(detail);
    expect(modale.dismiss).not.toHaveBeenCalled();
  });

  it('ricerca attiva solo sui campi di anagrafica', () => {
    const fixture = crea(categoria(11));

    expect(campiConRicerca(fixture)).toEqual(['modalitaPagamentoId']);
  });
});
