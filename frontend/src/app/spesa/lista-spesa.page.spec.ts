import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import {
  ActionSheetController,
  AlertController,
  type IonItemSliding,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { ArticoloSpesa, ListaSpesa } from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { ConnettivitaService } from '../core/offline/connettivita.service';

import { ListaSpesaPage } from './lista-spesa.page';
import { ListeSpesaService } from './liste-spesa.service';

const articolo = (id: number, nome: string, altro: Partial<ArticoloSpesa> = {}): ArticoloSpesa => ({
  id,
  nome,
  quantita: null,
  nota: null,
  acquistato: false,
  acquistatoIl: null,
  acquistatoDaNome: null,
  creatoDaNome: 'Mario',
  ...altro,
});

const LATTE = articolo(1, 'Latte', { quantita: '2 l', nota: 'scremato' });
const UOVA = articolo(2, 'Uova');
const PANE = articolo(3, 'Pane', { acquistato: true, acquistatoDaNome: 'Anna' });
const LISTA: ListaSpesa = { id: 5, nome: 'Supermercato', articoli: [LATTE, UOVA, PANE] };

interface Pulsante {
  text: string;
  disabled?: boolean;
  handler?: () => void;
}

describe('ListaSpesaPage', () => {
  const servizio = {
    listaConOrigine: vi.fn(),
    aggiungiArticolo: vi.fn(),
    impostaAcquistato: vi.fn(),
    eliminaArticolo: vi.fn(),
    rimuoviAcquistati: vi.fn(),
  };
  const toast = { create: vi.fn() };
  const alert = { create: vi.fn() };
  const azioni = { create: vi.fn() };
  const modali = { create: vi.fn() };
  const sliding = { close: vi.fn() } as unknown as IonItemSliding;

  const dalServer = (dati: ListaSpesa) => ({ dati, origine: 'server', salvatoIl: null });

  beforeEach(() => {
    vi.clearAllMocks();
    servizio.listaConOrigine.mockResolvedValue(dalServer(LISTA));
    toast.create.mockResolvedValue({ present: vi.fn() });
    alert.create.mockResolvedValue({
      present: vi.fn(),
      onDidDismiss: () => Promise.resolve({ role: 'destructive' }),
    });
    azioni.create.mockResolvedValue({ present: vi.fn() });
    TestBed.configureTestingModule({
      imports: [ListaSpesaPage],
      providers: [
        provideRouter([]),
        { provide: ListeSpesaService, useValue: servizio },
        { provide: AbitazioneCorrenteService, useValue: { abitazioneId: signal(7) } },
        { provide: ConnettivitaService, useValue: { online: signal(true) } },
        { provide: ModalController, useValue: modali },
        { provide: AlertController, useValue: alert },
        { provide: ActionSheetController, useValue: azioni },
        { provide: ToastController, useValue: toast },
      ],
    });
    // L'intestazione ha componenti con servizi propri, non interessanti qui.
    TestBed.overrideComponent(ListaSpesaPage, {
      set: { schemas: [] },
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    Reflect.deleteProperty(navigator, 'canShare');
    Reflect.deleteProperty(navigator, 'share');
  });

  async function stabilizza(fixture: ComponentFixture<ListaSpesaPage>): Promise<HTMLElement> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  async function crea(): Promise<{ fixture: ComponentFixture<ListaSpesaPage>; el: HTMLElement }> {
    const fixture = TestBed.createComponent(ListaSpesaPage);
    fixture.componentRef.setInput('id', '5');
    return { fixture, el: await stabilizza(fixture) };
  }

  /** Simula il tocco: Ionic cambia `checked` e poi emette ionChange. */
  function tocca(el: HTMLElement, indice: number): HTMLIonCheckboxElement {
    const casella = el.querySelectorAll<HTMLIonCheckboxElement>('ion-checkbox')[indice];
    casella.checked = !casella.checked;
    casella.dispatchEvent(new CustomEvent('ionChange', { detail: { checked: casella.checked } }));
    return casella;
  }

  async function pulsanti(fixture: ComponentFixture<ListaSpesaPage>): Promise<Pulsante[]> {
    await fixture.componentInstance.menu();
    return azioni.create.mock.calls.at(-1)![0].buttons as Pulsante[];
  }

  const disattivati = (lista: Pulsante[]): string[] => lista.filter((p) => p.disabled).map((p) => p.text);

  it('mostra gli articoli nell’ordine ricevuto, con gli acquistati barrati e il loro autore', async () => {
    const { el } = await crea();

    expect(servizio.listaConOrigine).toHaveBeenCalledWith(5);
    const righe = [...el.querySelectorAll('ion-item.articolo')];
    expect(righe.map((r) => r.querySelector('h2')?.textContent?.trim())).toEqual(['Latte', 'Uova', 'Pane']);
    expect(righe.map((r) => r.classList.contains('acquistato'))).toEqual([false, false, true]);
    expect(righe[2].textContent).toContain('acquistato da Anna');
  });

  it('spunta un articolo e ricarica la lista', async () => {
    const { fixture, el } = await crea();

    tocca(el, 0);
    await stabilizza(fixture);

    expect(servizio.impostaAcquistato).toHaveBeenCalledWith(5, 1, true);
    expect(servizio.listaConOrigine).toHaveBeenCalledTimes(2);
  });

  it('offline la spunta lascia l’articolo invariato', async () => {
    const { fixture, el } = await crea();
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);

    const casella = tocca(el, 0);
    await stabilizza(fixture);

    expect(casella.checked).toBe(false);
    expect(servizio.impostaAcquistato).not.toHaveBeenCalled();
    expect(toast.create.mock.calls[0][0].message).toBe('Serve la connessione');
  });

  it('offline il pulsante + non apre la modale', async () => {
    const { fixture } = await crea();
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);

    await fixture.componentInstance.apri();

    expect(modali.create).not.toHaveBeenCalled();
    expect(toast.create.mock.calls[0][0].message).toBe('Serve la connessione');
  });

  it('dal campo rapido aggiunge il solo nome', async () => {
    const { fixture } = await crea();

    fixture.componentInstance.nuovo.set('  Burro ');
    await fixture.componentInstance.aggiungi();

    expect(servizio.aggiungiArticolo).toHaveBeenCalledWith(5, { nome: 'Burro', quantita: null, nota: null });
    expect(fixture.componentInstance.nuovo()).toBe('');
  });

  it('rimuove gli acquistati solo dopo la conferma', async () => {
    const { fixture } = await crea();

    await fixture.componentInstance.rimuoviAcquistati();

    expect(alert.create).toHaveBeenCalled();
    expect(servizio.rimuoviAcquistati).toHaveBeenCalledWith(5);
  });

  it('senza conferma non rimuove nulla', async () => {
    alert.create.mockResolvedValue({ present: vi.fn(), onDidDismiss: () => Promise.resolve({ role: 'cancel' }) });
    const { fixture } = await crea();

    await fixture.componentInstance.rimuoviAcquistati();

    expect(servizio.rimuoviAcquistati).not.toHaveBeenCalled();
  });

  it('elimina un articolo', async () => {
    const { fixture } = await crea();

    await fixture.componentInstance.elimina(UOVA, sliding);

    expect(servizio.eliminaArticolo).toHaveBeenCalledWith(5, 2);
  });

  it('disattiva i comandi del menu secondo il contenuto della lista', async () => {
    const { fixture } = await crea();
    expect(disattivati(await pulsanti(fixture))).toEqual([]);

    fixture.componentInstance.lista.set({ ...LISTA, articoli: [PANE] });
    expect(disattivati(await pulsanti(fixture))).toEqual(['Stampa PDF', 'Condividi su WhatsApp']);

    fixture.componentInstance.lista.set({ ...LISTA, articoli: [UOVA] });
    expect(disattivati(await pulsanti(fixture))).toEqual(['Rimuovi acquistati']);
  });

  it('apre WhatsApp con gli articoli da acquistare, anche offline', async () => {
    const apri = vi.spyOn(window, 'open').mockReturnValue(null);
    const { fixture } = await crea();
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);

    (await pulsanti(fixture)).find((p) => p.text === 'Condividi su WhatsApp')!.handler!();

    const testo = '🛒 Supermercato\n\n☐ Latte — 2 l (scremato)\n☐ Uova';
    expect(apri).toHaveBeenCalledWith(`https://wa.me/?text=${encodeURIComponent(testo)}`, '_blank', 'noopener');
  });

  it('condivide il PDF dove il dispositivo lo consente', async () => {
    const share = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'canShare', { value: () => true, configurable: true });
    Object.defineProperty(navigator, 'share', { value: share, configurable: true });
    const { fixture } = await crea();

    await fixture.componentInstance.stampa();

    const [file] = share.mock.calls[0][0].files as File[];
    expect(file.name).toBe('Lista spesa - Supermercato.pdf');
  });

  it('altrimenti scarica il PDF', async () => {
    const crearUrl = vi.fn().mockReturnValue('blob:lista');
    URL.createObjectURL = crearUrl;
    URL.revokeObjectURL = vi.fn();
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    const { fixture } = await crea();

    await fixture.componentInstance.stampa();

    expect((crearUrl.mock.calls[0][0] as File).name).toBe('Lista spesa - Supermercato.pdf');
    expect(click).toHaveBeenCalled();
  });

  it('offline senza dati salvati lo dice invece di mostrare una lista vuota', async () => {
    servizio.listaConOrigine.mockRejectedValue(new DatiNonDisponibiliOffline());

    const { el } = await crea();

    expect(el.textContent).toContain('Dati non disponibili offline');
    expect(el.textContent).not.toContain('La lista è vuota');
  });
});
