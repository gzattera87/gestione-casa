import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { ConnettivitaService } from '../../core/offline/connettivita.service';

import { ImportazionePage } from './importazione.page';
import { type AnteprimaImportazione, ImportazioneService, type RigaAnteprima } from './importazione.service';

const valida = (riga: number, importo = 10): RigaAnteprima => ({
  riga,
  stato: 'Valida',
  errori: [],
  data: '2027-01-10',
  tipo: 'Uscita',
  importo,
  categoria: 'Casa',
  modalita: 'Contanti',
  fornitore: null,
  descrizione: null,
  dati: {
    data: '2027-01-10',
    tipo: 'Uscita',
    importo,
    categoriaId: 3,
    modalitaPagamentoId: 1,
    fornitoreId: null,
    descrizione: null,
    riga,
  },
});

const conErrore = (riga: number): RigaAnteprima => ({
  ...valida(riga),
  stato: 'Errore',
  errori: ['La categoria «X» non esiste o è disattivata.'],
  dati: null,
});

const duplicato = (riga: number): RigaAnteprima => ({ ...valida(riga, 5), stato: 'PossibileDuplicato' });

const anteprima = (righe: RigaAnteprima[]): AnteprimaImportazione => ({
  righe,
  totali: { entrate: 0, uscite: 0 },
  righeErrore: righe.filter((r) => r.stato === 'Errore').length,
});

describe('ImportazionePage', () => {
  let fixture: ComponentFixture<ImportazionePage>;
  let pagina: ImportazionePage;
  const online = signal(true);
  const servizio = {
    scaricaModello: vi.fn(() => Promise.resolve()),
    anteprima: vi.fn(),
    conferma: vi.fn(),
  };

  const testo = () => (fixture.nativeElement as HTMLElement).textContent ?? '';
  const pulsanteImporta = () =>
    [...(fixture.nativeElement as HTMLElement).querySelectorAll('ion-button')].find(
      (b) => b.textContent?.trim() === 'Importa',
    ) as HTMLIonButtonElement;
  const scegliFile = async (righe: RigaAnteprima[]) => {
    servizio.anteprima.mockResolvedValue(anteprima(righe));
    const campo = document.createElement('input');
    Object.defineProperty(campo, 'files', { value: [new File(['x'], 'spese.xlsx')] });
    await pagina.fileScelto({ target: campo } as unknown as Event);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    online.set(true);
    vi.clearAllMocks();
    await TestBed.configureTestingModule({
      imports: [ImportazionePage],
      providers: [
        provideRouter([]),
        { provide: ImportazioneService, useValue: servizio },
        { provide: ConnettivitaService, useValue: { online } },
        { provide: ToastController, useValue: { create: () => Promise.resolve({ present: () => Promise.resolve() }) } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(ImportazionePage);
    pagina = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('offline mostra l’avviso e disabilita le azioni', () => {
    online.set(false);
    fixture.detectChanges();

    expect(testo()).toContain("L'importazione richiede la connessione.");
    const bottoni = [
      ...(fixture.nativeElement as HTMLElement).querySelectorAll('ion-button'),
    ] as HTMLIonButtonElement[];
    expect(bottoni.filter((b) => b.textContent?.includes('Scarica il modello'))[0].disabled).toBe(true);
    expect(bottoni.filter((b) => b.textContent?.includes('Scegli il file'))[0].disabled).toBe(true);
  });

  it('con righe valide mostra il riepilogo e abilita Importa', async () => {
    await scegliFile([valida(2, 10), valida(3, 20)]);

    expect(testo()).toContain('2 da importare');
    expect(pagina.puoImportare()).toBe(true);
    expect(pulsanteImporta().disabled).toBe(false);
  });

  it('con una riga in errore la conferma è bloccata e si vedono i motivi', async () => {
    await scegliFile([valida(2), conErrore(3)]);

    expect(pagina.puoImportare()).toBe(false);
    expect(pulsanteImporta().disabled).toBe(true);
    expect(testo()).toContain('non esiste o è disattivata');
  });

  it('i possibili duplicati arrivano deselezionati e si possono includere', async () => {
    await scegliFile([valida(2), duplicato(3)]);

    expect(pagina.riepilogo().numero).toBe(1);
    pagina.alterna(pagina.anteprima()!.righe[1], true);
    expect(pagina.riepilogo().numero).toBe(2);
    expect(pagina.riepilogo().uscite).toBe(15);
  });

  it('senza righe selezionate non si può importare', async () => {
    await scegliFile([valida(2)]);

    pagina.alterna(pagina.anteprima()!.righe[0], false);
    fixture.detectChanges();

    expect(pagina.puoImportare()).toBe(false);
    expect(pulsanteImporta().disabled).toBe(true);
  });

  it('conferma le sole righe selezionate e mostra l’esito', async () => {
    servizio.conferma.mockResolvedValue({ creati: 1 });
    await scegliFile([valida(2), duplicato(3)]);

    await pagina.importa();
    fixture.detectChanges();

    expect(servizio.conferma).toHaveBeenCalledWith([expect.objectContaining({ riga: 2 })]);
    expect(testo()).toContain('1 movimento importato');
    expect(pagina.esito()).toMatchObject({ anno: 2027, mese: 1 });
  });
});
