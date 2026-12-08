import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertController, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Ricorrenza } from '../core/modelli';

import { CategorieService } from './categorie.service';
import { FornitoriService } from './fornitori.service';
import { ModalitaPagamentoService } from './modalita-pagamento.service';
import { RicorrenzePage } from './ricorrenze.page';
import { RicorrenzeService } from './ricorrenze.service';
import { UtenzeService } from './utenze.service';

const ricorrenza = (dati: Partial<Ricorrenza>): Ricorrenza => ({
  id: 1,
  nome: 'Affitto',
  tipo: 'Uscita',
  importo: 750,
  categoriaId: 3,
  categoriaNome: 'Casa',
  modalitaPagamentoId: 1,
  modalitaNome: 'Conto corrente',
  modalitaDestinazioneId: null,
  modalitaDestinazioneNome: null,
  descrizione: null,
  frequenza: 'Mensile',
  intervallo: 1,
  dataInizio: '2027-01-05',
  dataFine: null,
  numeroOccorrenze: null,
  attiva: true,
  conclusa: false,
  prossimaData: '2027-03-05',
  prossimeDate: ['2027-03-05', '2027-04-05', '2027-05-05'],
  occorrenzeGenerate: 2,
  arretrati: 0,
  fornitoreId: null,
  fornitoreNome: null,
  utenzaId: null,
  utenzaNome: null,
  ...dati,
});

describe('RicorrenzePage', () => {
  const servizio = { elenco: vi.fn(), riattiva: vi.fn(), salta: vi.fn() };
  const categorie = { elenco: vi.fn() };
  const modalita = { elenco: vi.fn() };
  const fornitori = { elenco: vi.fn() };
  const utenze = { elenco: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const alert = { create: vi.fn() };

  beforeEach(async () => {
    vi.clearAllMocks();
    servizio.elenco.mockResolvedValue([
      ricorrenza({}),
      ricorrenza({
        id: 2,
        nome: 'Rata divano',
        importo: 120,
        dataInizio: '2027-02-15',
        numeroOccorrenze: 24,
        occorrenzeGenerate: 7,
        prossimaData: '2027-09-15',
      }),
      ricorrenza({ id: 3, nome: 'Palestra', importo: 40, attiva: false, arretrati: 2 }),
      ricorrenza({ id: 4, nome: 'Vecchio mutuo', conclusa: true, prossimaData: null, prossimeDate: [] }),
    ]);
    categorie.elenco.mockResolvedValue([]);
    modalita.elenco.mockResolvedValue([]);
    fornitori.elenco.mockResolvedValue([]);
    utenze.elenco.mockResolvedValue([]);

    await TestBed.configureTestingModule({
      imports: [RicorrenzePage],
      providers: [
        provideRouter([]),
        { provide: RicorrenzeService, useValue: servizio },
        { provide: CategorieService, useValue: categorie },
        { provide: ModalitaPagamentoService, useValue: modalita },
        { provide: FornitoriService, useValue: fornitori },
        { provide: UtenzeService, useValue: utenze },
        { provide: AbitazioneCorrenteService, useValue: { abitazioneId: signal<number | null>(7) } },
        { provide: ModalController, useValue: { create: vi.fn() } },
        { provide: AlertController, useValue: alert },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();
  });

  async function stabilizza(fixture: ComponentFixture<RicorrenzePage>): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
  }

  it('elenco: nome, importo, ripetizione, prossima data e stato di ogni ricorrenza', async () => {
    const fixture = TestBed.createComponent(RicorrenzePage);
    await stabilizza(fixture);
    const pagina = fixture.componentInstance;

    expect(servizio.elenco).toHaveBeenCalledWith({ includiInattive: true });
    expect(pagina.riepilogo(pagina.ricorrenze()![0])).toBe('Affitto · 750,00 € · ogni mese il 5 · prossima 05/03/2027');

    const righe = Array.from(fixture.nativeElement.querySelectorAll('.ricorrenza')) as HTMLElement[];
    expect(righe).toHaveLength(4);
    expect(righe[0].querySelector('h2')?.textContent?.trim()).toBe('Affitto');
    expect(righe[0].querySelector('.dettaglio')?.textContent?.trim()).toBe(
      '750,00 € · ogni mese il 5 · prossima 05/03/2027',
    );
    expect(righe.map((r) => r.querySelector('.stato')?.textContent?.trim())).toEqual([
      'Attiva',
      'Rata 7 di 24',
      'Sospesa · 2 da registrare',
      'Conclusa',
    ]);
  });

  it("Elenco: la ricorrenza collegata a un'utenza mostra l'icona delle bollette e il nome dell'utenza", async () => {
    servizio.elenco.mockResolvedValue([
      ricorrenza({
        id: 5,
        nome: 'Internet',
        categoriaId: null,
        categoriaNome: null,
        utenzaId: 30,
        utenzaNome: 'Fibra casa',
      }),
      ricorrenza({ id: 6, nome: 'Affitto' }),
    ]);
    const fixture = TestBed.createComponent(RicorrenzePage);
    await stabilizza(fixture);

    const righe = Array.from(fixture.nativeElement.querySelectorAll('.ricorrenza')) as HTMLElement[];
    expect(righe[0].querySelector('h2')?.textContent?.replace(/\s+/g, ' ').trim()).toBe('Internet · Fibra casa');
    expect(righe[0].querySelector('ion-icon.bollette')?.getAttribute('aria-label')).toBe('Registra bollette');
    expect(righe[1].querySelector('ion-icon.bollette')).toBeNull();
    expect(righe[1].querySelector('.utenza')).toBeNull();
  });

  it('riattivando una ricorrenza con arretrati chiede se registrarli o ripartire da oggi', async () => {
    alert.create.mockResolvedValue({
      present: vi.fn(),
      onDidDismiss: vi.fn().mockResolvedValue({ role: 'Salta' }),
    });
    servizio.riattiva.mockResolvedValue(ricorrenza({ id: 3, nome: 'Palestra' }));
    const fixture = TestBed.createComponent(RicorrenzePage);
    await stabilizza(fixture);

    await fixture.componentInstance.riattiva(fixture.componentInstance.ricorrenze()![2]);

    expect(alert.create).toHaveBeenCalledTimes(1);
    expect(servizio.riattiva).toHaveBeenCalledWith(3, 'Salta');
  });

  it('annullando la scelta sugli arretrati non riattiva', async () => {
    alert.create.mockResolvedValue({
      present: vi.fn(),
      onDidDismiss: vi.fn().mockResolvedValue({ role: 'cancel' }),
    });
    const fixture = TestBed.createComponent(RicorrenzePage);
    await stabilizza(fixture);

    await fixture.componentInstance.riattiva(fixture.componentInstance.ricorrenze()![2]);

    expect(servizio.riattiva).not.toHaveBeenCalled();
  });
});
