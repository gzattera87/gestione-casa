import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Conto, SaldiConti } from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { ConnettivitaService } from '../core/offline/connettivita.service';

import { ContiAnagraficaPage, descriviIntestatari } from './conti-anagrafica.page';
import { ContiService } from './conti.service';

const conto = (id: number, nome: string, intestatari: string[], attivo = true): Conto => ({
  id,
  nome,
  istituto: null,
  intestatari: intestatari.map((n, i) => ({ utenteId: i + 1, nome: n })),
  saldoIniziale: 0,
  dataSaldoIniziale: null,
  icona: null,
  ordine: id,
  attivo,
  modalita: [],
});

const CONTI = [
  conto(1, 'Conto Anna', ['Anna']),
  conto(2, 'Conto famiglia', ['Mario', 'Anna']),
  conto(3, 'Cassa comune', []),
  conto(4, 'Vecchio conto', [], false),
];

const SALDI: SaldiConti = {
  conti: [
    { id: 1, nome: 'Conto Anna', intestatari: [], saldo: 1200 },
    { id: 2, nome: 'Conto famiglia', intestatari: [], saldo: -150.5 },
    { id: 3, nome: 'Cassa comune', intestatari: [], saldo: 0 },
  ],
  totale: 1049.5,
};

const dalServer = <T>(dati: T) => ({ dati, origine: 'server' as const, salvatoIl: null });
const dallaCache = <T>(dati: T) => ({ dati, origine: 'cache' as const, salvatoIl: '2027-12-08T10:37:00' });

describe('ContiAnagraficaPage', () => {
  const servizio = { elencoConOrigine: vi.fn(), saldiConOrigine: vi.fn(), elimina: vi.fn(), riordina: vi.fn() };
  const modali = { create: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const online = signal(true);
  let onLine: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    vi.clearAllMocks();
    online.set(true);
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    servizio.elencoConOrigine.mockResolvedValue(dalServer(CONTI));
    servizio.saldiConOrigine.mockResolvedValue(dalServer(SALDI));

    await TestBed.configureTestingModule({
      imports: [ContiAnagraficaPage],
      providers: [
        provideRouter([]),
        { provide: ContiService, useValue: servizio },
        { provide: AbitazioneCorrenteService, useValue: { abitazioneId: signal<number | null>(7) } },
        { provide: ConnettivitaService, useValue: { online } },
        { provide: ModalController, useValue: modali },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();
  });

  afterEach(() => onLine.mockRestore());

  async function stabilizza(fixture: ComponentFixture<ContiAnagraficaPage>): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
  }

  const testi = (fixture: ComponentFixture<ContiAnagraficaPage>, selettore: string): string[] =>
    Array.from(fixture.nativeElement.querySelectorAll(selettore) as NodeListOf<HTMLElement>).map((e) =>
      e.textContent!.replace(/\s+/g, ' ').trim(),
    );

  it('descrive gli intestatari: comune, personale o cointestato', () => {
    expect(descriviIntestatari([])).toBe('Comune della casa');
    expect(descriviIntestatari([{ utenteId: 1, nome: 'Anna' }])).toBe('Anna');
    expect(
      descriviIntestatari([
        { utenteId: 1, nome: 'Mario' },
        { utenteId: 2, nome: 'Anna' },
      ]),
    ).toBe('Cointestato · Mario, Anna');
  });

  it('Elenco conti con saldi: intestatari, saldo in rosso se negativo e totale', async () => {
    const fixture = TestBed.createComponent(ContiAnagraficaPage);
    await stabilizza(fixture);

    expect(servizio.elencoConOrigine).toHaveBeenCalledWith({ includiInattivi: true });
    expect(testi(fixture, '.conto h2')).toEqual(['Conto Anna', 'Conto famiglia', 'Cassa comune', 'Vecchio conto']);
    expect(testi(fixture, '.conto .intestatari').slice(0, 3)).toEqual([
      'Anna',
      'Cointestato · Mario, Anna',
      'Comune della casa',
    ]);
    const saldi = fixture.nativeElement.querySelectorAll('.conto ion-note.saldo') as NodeListOf<HTMLIonNoteElement>;
    expect(saldi).toHaveLength(3);
    // La proprietà è immediata; l'attributo lo scrive Ionic al render, in modo asincrono.
    expect(saldi[0].color).toBeUndefined();
    expect(saldi[1].color).toBe('danger');
    expect(testi(fixture, '.saldo.totale')[0]).toMatch(/1[.,]049[.,]50/);
    expect(fixture.nativeElement.querySelector('.banner-cache')).toBeNull();
  });

  it('Consultazione dei conti senza rete: mostra i dati salvati con la data', async () => {
    online.set(false);
    onLine.mockReturnValue(false);
    servizio.elencoConOrigine.mockResolvedValue(dallaCache(CONTI));
    servizio.saldiConOrigine.mockResolvedValue(dallaCache(SALDI));
    const fixture = TestBed.createComponent(ContiAnagraficaPage);
    await stabilizza(fixture);

    expect(testi(fixture, '.banner-cache')[0]).toBe('Offline · dati del 08/12 alle 10:37');
    expect(testi(fixture, '.conto h2')).toHaveLength(4);
    expect(fixture.nativeElement.querySelector('ion-item-sliding').disabled).toBe(true);
    expect(fixture.nativeElement.querySelector('ion-reorder-group').disabled).toBe(true);
  });

  it('Conti mai scaricati: offline mostra "Dati non disponibili offline"', async () => {
    online.set(false);
    onLine.mockReturnValue(false);
    servizio.elencoConOrigine.mockRejectedValue(new DatiNonDisponibiliOffline());
    servizio.saldiConOrigine.mockRejectedValue(new DatiNonDisponibiliOffline());
    const fixture = TestBed.createComponent(ContiAnagraficaPage);
    await stabilizza(fixture);

    expect(testi(fixture, '.non-disponibile')[0]).toBe('Dati non disponibili offline');
    expect(fixture.nativeElement.querySelector('.conto')).toBeNull();
    expect(toast.create).not.toHaveBeenCalled();
  });

  it('Ritorno online: ricarica dal server e toglie l’indicazione offline', async () => {
    online.set(false);
    onLine.mockReturnValue(false);
    servizio.elencoConOrigine.mockResolvedValue(dallaCache(CONTI));
    servizio.saldiConOrigine.mockResolvedValue(dallaCache(SALDI));
    const fixture = TestBed.createComponent(ContiAnagraficaPage);
    await stabilizza(fixture);
    expect(fixture.nativeElement.querySelector('.banner-cache')).not.toBeNull();

    servizio.elencoConOrigine.mockResolvedValue(dalServer(CONTI));
    servizio.saldiConOrigine.mockResolvedValue(dalServer(SALDI));
    onLine.mockReturnValue(true);
    online.set(true);
    await stabilizza(fixture);

    expect(servizio.elencoConOrigine).toHaveBeenCalledTimes(2);
    expect(fixture.nativeElement.querySelector('.banner-cache')).toBeNull();
  });

  it('Nuovo conto offline: "Serve la connessione" e nessuna modale', async () => {
    online.set(false);
    onLine.mockReturnValue(false);
    const fixture = TestBed.createComponent(ContiAnagraficaPage);
    await stabilizza(fixture);

    await fixture.componentInstance.apri();

    expect(modali.create).not.toHaveBeenCalled();
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ message: 'Serve la connessione' }));
  });

  it('eliminando un conto con modalità collegate avvisa che è stato disattivato', async () => {
    servizio.elimina.mockResolvedValue(undefined);
    const fixture = TestBed.createComponent(ContiAnagraficaPage);
    await stabilizza(fixture);
    const sliding = { close: vi.fn().mockResolvedValue(undefined) };

    await fixture.componentInstance.elimina(CONTI[0], sliding as never);

    expect(servizio.elimina).toHaveBeenCalledWith(1);
    expect(toast.create).toHaveBeenCalledWith(
      expect.objectContaining({ message: '"Conto Anna" ha modalità collegate: è stato disattivato.' }),
    );
  });

  it('Riordino: invia il nuovo ordine', async () => {
    servizio.riordina.mockResolvedValue(undefined);
    const fixture = TestBed.createComponent(ContiAnagraficaPage);
    await stabilizza(fixture);
    const evento = { detail: { complete: vi.fn(() => [CONTI[1], CONTI[0], CONTI[2], CONTI[3]]) } };

    await fixture.componentInstance.riordina(evento as never);

    expect(servizio.riordina).toHaveBeenCalledWith([
      { id: 2, ordine: 0 },
      { id: 1, ordine: 1 },
      { id: 3, ordine: 2 },
      { id: 4, ordine: 3 },
    ]);
  });
});
