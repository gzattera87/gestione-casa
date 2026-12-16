import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Conto, ModalitaPagamento } from '../core/modelli';
import { NUOVO } from '../shared/lookup-nuovo/lookup-nuovo.directive';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { ContiService } from './conti.service';
import { ModalitaModaleComponent } from './modalita-modale.component';
import { ModalitaPagamentoService } from './modalita-pagamento.service';

const conto = (id: number, nome: string, attivo = true): Conto => ({
  id,
  nome,
  istituto: null,
  intestatari: [],
  saldoIniziale: 0,
  dataSaldoIniziale: null,
  icona: null,
  ordine: 0,
  attivo,
  modalita: [],
});

const CONTI = [conto(1, 'Conto BancaX'), conto(2, 'Conto chiuso', false), conto(3, 'Conto vecchio', false)];

const modalita = (dati: Partial<ModalitaPagamento> = {}): ModalitaPagamento => ({
  id: 4,
  nome: 'Bancomat Mario',
  tipo: 'Carta',
  titolareUtenteId: null,
  titolareNome: null,
  contoId: 2,
  contoNome: 'Conto chiuso',
  intestatarioUnicoContoId: null,
  utilizzabilePerEntrate: true,
  icona: null,
  ordine: 0,
  predefinita: false,
  attiva: true,
  ...dati,
});

describe('ModalitaModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const conti = { elenco: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };
  const modali = { create: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  let onLine: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    vi.clearAllMocks();
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    conti.elenco.mockResolvedValue(CONTI);
    TestBed.configureTestingModule({
      imports: [ModalitaModaleComponent],
      providers: [
        { provide: ModalitaPagamentoService, useValue: servizio },
        { provide: ContiService, useValue: conti },
        { provide: ModalController, useValue: { ...modale, ...modali } },
        { provide: ToastController, useValue: toast },
        { provide: AbitazioneCorrenteService, useValue: { me: signal(null) } },
      ],
    });
  });

  afterEach(() => onLine.mockRestore());

  async function crea(
    input: { modalita?: ModalitaPagamento } = {},
  ): Promise<ComponentFixture<ModalitaModaleComponent>> {
    const fixture = TestBed.createComponent(ModalitaModaleComponent);
    if (input.modalita) fixture.componentRef.setInput('modalita', input.modalita);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const opzioniConto = (fixture: ComponentFixture<ModalitaModaleComponent>): (string | undefined)[] =>
    Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('ion-select.conto ion-select-option')).map((o) =>
      o.textContent?.trim(),
    );

  it('non ha più saldo iniziale né conto di addebito; il campo Conto c’è per ogni tipo', async () => {
    const fixture = await crea();
    const componente = fixture.componentInstance;

    expect(Object.keys(componente.form.controls)).not.toContain('saldoIniziale');
    expect(Object.keys(componente.form.controls)).not.toContain('contoAddebitoId');
    expect(opzioniConto(fixture)).toEqual(['Nessun conto', 'Conto BancaX', '+ Nuovo…']);

    componente.form.controls.tipo.setValue('PortafoglioDigitale');
    fixture.detectChanges();
    expect(opzioniConto(fixture)).toEqual(['Nessun conto', 'Conto BancaX', '+ Nuovo…']);
  });

  it('Conto collegato per tipi diversi da Carta: invia contoId senza i campi rimossi', async () => {
    servizio.crea.mockResolvedValue({ id: 9 });
    const componente = (await crea()).componentInstance;
    componente.form.patchValue({ nome: 'Satispay', tipo: 'PortafoglioDigitale', contoId: 1 });

    await componente.salva();

    const richiesta = servizio.crea.mock.calls[0][0];
    expect(richiesta).toEqual(expect.objectContaining({ nome: 'Satispay', tipo: 'PortafoglioDigitale', contoId: 1 }));
    expect(richiesta).not.toHaveProperty('saldoIniziale');
    expect(richiesta).not.toHaveProperty('dataSaldoIniziale');
    expect(richiesta).not.toHaveProperty('contoAddebitoId');
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 9 }, 'salvata');
  });

  it('il conto disattivato già collegato resta proposto e selezionato', async () => {
    const fixture = await crea({ modalita: modalita() });

    expect(opzioniConto(fixture)).toEqual(['Nessun conto', 'Conto BancaX', 'Conto chiuso', '+ Nuovo…']);
    expect(fixture.componentInstance.form.controls.contoId.value).toBe(2);
  });

  it('Nuovo conto dalla modalità: apre la modale del conto e seleziona quello creato senza toccare gli altri campi', async () => {
    const deposito = conto(7, 'Conto deposito');
    modali.create.mockResolvedValue({
      present: vi.fn(),
      onWillDismiss: vi.fn().mockResolvedValue({ data: deposito, role: 'salvato' }),
    });
    const fixture = await crea();
    const componente = fixture.componentInstance;
    componente.form.patchValue({ nome: 'Bonifico risparmio', tipo: 'Conto' });

    componente.form.controls.contoId.setValue(NUOVO);
    await vi.waitFor(() => expect(componente.form.controls.contoId.value).toBe(7));
    fixture.detectChanges();

    expect(modali.create.mock.calls[0][0].component.name).toContain('ContoModaleComponent');
    expect(componente.form.controls.nome.value).toBe('Bonifico risparmio');
    expect(componente.form.controls.tipo.value).toBe('Conto');
    expect(opzioniConto(fixture)).toContain('Conto deposito');
  });

  it('Nuovo conto in linea offline: "Serve la connessione" e il campo resta invariato', async () => {
    const componente = (await crea()).componentInstance;
    componente.form.controls.contoId.setValue(1);
    onLine.mockReturnValue(false);

    componente.form.controls.contoId.setValue(NUOVO);
    await vi.waitFor(() =>
      expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ message: 'Serve la connessione' })),
    );

    expect(modali.create).not.toHaveBeenCalled();
    expect(componente.form.controls.contoId.value).toBe(1);
  });

  it('ricerca attiva solo sui campi di anagrafica', async () => {
    const fixture = await crea();

    expect(campiConRicerca(fixture)).toEqual(['contoId']);
  });
});
