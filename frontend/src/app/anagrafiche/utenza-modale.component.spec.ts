import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Fornitore, Utenza } from '../core/modelli';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { CategorieUtenzaService } from './categorie-utenza.service';
import { FornitoriService } from './fornitori.service';
import { ModalitaPagamentoService } from './modalita-pagamento.service';
import { UtenzaModaleComponent } from './utenza-modale.component';
import { UtenzePage } from './utenze.page';
import { UtenzeService } from './utenze.service';

const fornitore = (id: number, nome: string, attiva = true): Fornitore => ({ id, nome, note: null, attiva });
const FORNITORI = [fornitore(1, 'EnergiaX', false), fornitore(2, 'FibraNet'), fornitore(3, 'Vecchio gestore', false)];

const utenza = (dati: Partial<Utenza>): Utenza => ({
  id: 4,
  nome: 'Luce casa',
  tipo: 'Luce',
  fornitoreId: 1,
  fornitoreNome: 'EnergiaX',
  codiceFornitura: 'IT001E12345678',
  unitaMisura: 'kWh',
  modalitaPagamentoId: null,
  modalitaPagamentoNome: null,
  attiva: true,
  pagamentoAutomatico: false,
  ...dati,
});

describe('UtenzaModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [UtenzaModaleComponent],
      providers: [
        { provide: UtenzeService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(input: { utenza?: Utenza; fornitori?: Fornitore[] } = {}): ComponentFixture<UtenzaModaleComponent> {
    const fixture = TestBed.createComponent(UtenzaModaleComponent);
    if (input.utenza) fixture.componentRef.setInput('utenza', input.utenza);
    fixture.componentRef.setInput('fornitori', input.fornitori ?? FORNITORI);
    fixture.detectChanges();
    return fixture;
  }

  it('sceglie il fornitore dall\'anagrafica: attivi e "Nessuno", nessun campo di testo libero', () => {
    const fixture = crea();
    const el = fixture.nativeElement as HTMLElement;

    const opzioni = Array.from(el.querySelectorAll('ion-select.fornitore ion-select-option')).map((o) =>
      o.textContent?.trim(),
    );
    expect(opzioni).toEqual(['Nessuno', 'FibraNet', '+ Nuovo…']);
    expect(el.querySelector('ion-input[formcontrolname="fornitore"]')).toBeNull();
    expect(fixture.componentInstance.form.controls.fornitoreId.value).toBeNull();
    expect(fixture.componentInstance.form.controls.pagamentoAutomatico.value).toBe(false);
  });

  it('Creazione utenza luce: invia fornitoreId e pagamento automatico', async () => {
    servizio.crea.mockResolvedValue({ id: 9 });
    const componente = crea().componentInstance;
    componente.form.patchValue({ nome: 'Fibra casa', tipo: 'Internet', fornitoreId: 2, pagamentoAutomatico: true });

    await componente.salva();

    expect(servizio.crea).toHaveBeenCalledWith(
      expect.objectContaining({ nome: 'Fibra casa', fornitoreId: 2, pagamentoAutomatico: true, attiva: null }),
    );
    expect(servizio.crea.mock.calls[0][0]).not.toHaveProperty('fornitore');
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 9 }, 'salvata');
  });

  it('Fornitore disattivato già indicato: resta proposto e viene mantenuto', async () => {
    servizio.modifica.mockResolvedValue({ id: 4 });
    const fixture = crea({ utenza: utenza({}) });
    const componente = fixture.componentInstance;

    expect(componente.fornitoriProposti().map((f) => f.nome)).toEqual(['EnergiaX', 'FibraNet']);
    expect(componente.form.controls.fornitoreId.value).toBe(1);

    componente.form.controls.codiceFornitura.setValue('IT001E99999999');
    await componente.salva();

    expect(servizio.modifica).toHaveBeenCalledWith(
      4,
      expect.objectContaining({ fornitoreId: 1, codiceFornitura: 'IT001E99999999', pagamentoAutomatico: false }),
    );
  });

  it('Categoria: propone le attive e quella già assegnata, e la invia', async () => {
    servizio.modifica.mockResolvedValue({ id: 4 });
    const fixture = TestBed.createComponent(UtenzaModaleComponent);
    fixture.componentRef.setInput('utenza', utenza({ categoriaUtenzaId: 1, categoriaUtenzaNome: 'Energia' }));
    fixture.componentRef.setInput('categorie', [
      { id: 1, nome: 'Energia', attiva: false },
      { id: 2, nome: 'Servizi', attiva: true },
      { id: 3, nome: 'Vecchia', attiva: false },
    ]);
    fixture.detectChanges();

    const opzioni = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('ion-select.categoria-utenza ion-select-option'),
    ).map((o) => o.textContent?.trim());
    expect(opzioni).toEqual(['Nessuna', 'Energia', 'Servizi', '+ Nuovo…']);

    await fixture.componentInstance.salva();

    expect(servizio.modifica).toHaveBeenCalledWith(4, expect.objectContaining({ categoriaUtenzaId: 1 }));
  });

  it('Attivazione: il toggle "Pagamento automatico" salva il flag', async () => {
    servizio.modifica.mockResolvedValue({ id: 4 });
    const fixture = crea({ utenza: utenza({ nome: 'Fibra casa', tipo: 'Internet', unitaMisura: 'Nessuna' }) });
    const toggle = fixture.nativeElement.querySelector('ion-toggle.pagamento-automatico') as HTMLElement;
    expect(toggle.textContent).toContain('Pagamento automatico');

    fixture.componentInstance.form.controls.pagamentoAutomatico.setValue(true);
    await fixture.componentInstance.salva();

    expect(servizio.modifica).toHaveBeenCalledWith(4, expect.objectContaining({ pagamentoAutomatico: true }));
  });

  it('ricerca attiva solo sui campi di anagrafica', () => {
    const fixture = crea();

    expect(campiConRicerca(fixture)).toEqual(['categoriaUtenzaId', 'fornitoreId', 'modalitaPagamentoId']);
  });
});

describe('UtenzePage', () => {
  it('Attivazione: l\'elenco mostra il nome del fornitore e "Addebito automatico"', async () => {
    await TestBed.configureTestingModule({
      imports: [UtenzePage],
      providers: [
        provideRouter([]),
        {
          provide: UtenzeService,
          useValue: {
            elenco: vi.fn().mockResolvedValue([
              utenza({}),
              utenza({
                id: 5,
                nome: 'Fibra casa',
                tipo: 'Internet',
                fornitoreId: 2,
                fornitoreNome: 'FibraNet',
                codiceFornitura: null,
                pagamentoAutomatico: true,
                categoriaUtenzaId: 1,
                categoriaUtenzaNome: 'Spesa energetica',
              }),
            ]),
          },
        },
        { provide: ModalitaPagamentoService, useValue: { elenco: vi.fn().mockResolvedValue([]) } },
        { provide: FornitoriService, useValue: { elenco: vi.fn().mockResolvedValue(FORNITORI) } },
        { provide: CategorieUtenzaService, useValue: { elenco: vi.fn().mockResolvedValue([]) } },
        { provide: AbitazioneCorrenteService, useValue: { abitazioneId: signal<number | null>(7) } },
        { provide: ModalController, useValue: { create: vi.fn() } },
        { provide: ToastController, useValue: { create: vi.fn() } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(UtenzePage);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();

    const righe = Array.from(fixture.nativeElement.querySelectorAll('.utenza')) as HTMLElement[];
    expect(righe.map((r) => r.querySelector('.dettaglio')?.textContent?.replace(/\s+/g, ' ').trim())).toEqual([
      'Luce · EnergiaX · IT001E12345678',
      'Internet · FibraNet · Spesa energetica',
    ]);
    expect(righe.map((r) => r.querySelector('.addebito-automatico')?.textContent?.trim() ?? null)).toEqual([
      null,
      'Addebito automatico',
    ]);
  });
});
