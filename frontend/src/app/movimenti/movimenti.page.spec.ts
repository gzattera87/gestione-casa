import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertController, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { CategorieService } from '../anagrafiche/categorie.service';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { RicorrenzeService } from '../anagrafiche/ricorrenze.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Esecuzione, MovimentiMese, Movimento } from '../core/modelli';
import { RipartizioneService } from '../ripartizione/ripartizione.service';

import { MovimentiPage } from './movimenti.page';
import { MovimentiService } from './movimenti.service';

const affitto: Movimento = {
  id: 9,
  tipo: 'Uscita',
  data: '2027-02-05',
  importo: 750,
  categoriaId: 3,
  categoriaNome: 'Casa',
  modalitaPagamentoId: 1,
  modalitaNome: 'Conto corrente',
  modalitaDestinazioneId: null,
  modalitaDestinazioneNome: null,
  creatoDaUtenteId: 1,
  creatoDaNome: 'Mario',
  descrizione: null,
  creatoIl: '2027-02-07T08:00:00Z',
  modificatoIl: '2027-02-07T08:00:00Z',
  movimentoRicorrenteId: 4,
  ricorrenzaNome: 'Affitto',
};

const mese = (movimenti: Movimento[]): MovimentiMese => ({
  anno: 2027,
  mese: 2,
  movimenti,
  totaleEntrate: 0,
  totaleUscite: 750,
  saldo: -750,
});

const esecuzione = (movimentiCreati: number, avvisi: string[] = []): Esecuzione => ({
  movimentiCreati,
  ricorrenze: movimentiCreati > 0 ? [{ id: 4, nome: 'Affitto', creati: movimentiCreati, avvisi }] : [],
});

describe('MovimentiPage', () => {
  const abitazioneId = signal<number | null>(7);
  const movimenti = { mese: vi.fn() };
  const toast = { create: vi.fn() };
  const ripartizione = { impostazioni: vi.fn() };
  let esegui: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    vi.clearAllMocks();
    abitazioneId.set(7);
    movimenti.mese.mockResolvedValue(mese([affitto]));
    toast.create.mockResolvedValue({ present: vi.fn() });
    ripartizione.impostazioni.mockResolvedValue({ attiva: false, dal: null, quote: [] });

    await TestBed.configureTestingModule({
      imports: [MovimentiPage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        { provide: MovimentiService, useValue: movimenti },
        { provide: CategorieService, useValue: { elenco: vi.fn().mockResolvedValue([]) } },
        { provide: ModalitaPagamentoService, useValue: { elenco: vi.fn().mockResolvedValue([]) } },
        { provide: RipartizioneService, useValue: ripartizione },
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            me: signal(null),
            abitazioni: signal([]),
            abitazione: signal(null),
            abitazioneId,
            urlApi: (r: string) => `http://api/${r}`,
          },
        },
        { provide: ModalController, useValue: { create: vi.fn() } },
        { provide: AlertController, useValue: { create: vi.fn() } },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();

    esegui = vi.spyOn(TestBed.inject(RicorrenzeService), 'esegui').mockResolvedValue(esecuzione(0));
  });

  async function stabilizza(fixture: ComponentFixture<MovimentiPage>): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
  }

  const messaggi = () => toast.create.mock.calls.map(([opzioni]) => (opzioni as { message: string }).message);

  it('chiede la generazione una sola volta per abitazione nella sessione', async () => {
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);
    expect(esegui).toHaveBeenCalledTimes(1);

    fixture.componentInstance.ionViewWillEnter();
    fixture.componentInstance.ionViewWillEnter();
    await stabilizza(fixture);
    expect(esegui).toHaveBeenCalledTimes(1);

    abitazioneId.set(8);
    await stabilizza(fixture);
    expect(esegui).toHaveBeenCalledTimes(2);

    abitazioneId.set(7);
    await stabilizza(fixture);
    const altraIstanza = TestBed.createComponent(MovimentiPage);
    await stabilizza(altraIstanza);
    expect(esegui).toHaveBeenCalledTimes(2);
  });

  it('senza movimenti registrati non mostra toast e non ricarica', async () => {
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    expect(messaggi()).toEqual([]);
    expect(movimenti.mese).toHaveBeenCalledTimes(1);
  });

  it('con movimenti registrati ricarica il mese e lo segnala, con gli avvisi a parte', async () => {
    esegui.mockResolvedValue(
      esecuzione(2, ['La modalità di pagamento di "Affitto" è disattivata: aggiorna la ricorrenza.']),
    );
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    expect(movimenti.mese).toHaveBeenCalledTimes(2);
    expect(messaggi()).toEqual([
      'Registrati 2 movimenti ricorrenti',
      'La modalità di pagamento di "Affitto" è disattivata: aggiorna la ricorrenza.',
    ]);
  });

  it("al singolare: 'Registrato 1 movimento ricorrente'", async () => {
    esegui.mockResolvedValue(esecuzione(1));
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    expect(messaggi()).toEqual(['Registrato 1 movimento ricorrente']);
  });

  it("se la generazione fallisce si riprova all'apertura successiva", async () => {
    esegui.mockRejectedValueOnce(new Error('offline'));
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    abitazioneId.set(8);
    await stabilizza(fixture);
    abitazioneId.set(7);
    await stabilizza(fixture);

    expect(esegui).toHaveBeenCalledTimes(3);
  });

  it("mostra l'icona della ripetizione sui movimenti generati", async () => {
    movimenti.mese.mockResolvedValue(
      mese([affitto, { ...affitto, id: 10, movimentoRicorrenteId: null, ricorrenzaNome: null }]),
    );
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    const icone = fixture.nativeElement.querySelectorAll('ion-icon.ricorrente');
    expect(icone).toHaveLength(1);
    expect(icone[0].getAttribute('aria-label')).toBe('Da ricorrenza: Affitto');
  });

  it('sotto le uscite ripartite mostra chi ha pagato e in quante parti', async () => {
    movimenti.mese.mockResolvedValue(
      mese([
        {
          ...affitto,
          pagatoDaUtenteId: 1,
          pagatoDaNome: 'Mario',
          divisione: 'Quote',
          quote: [
            { utenteId: 1, nome: 'Mario', importo: 375 },
            { utenteId: 2, nome: 'Anna', importo: 375 },
          ],
        },
        { ...affitto, id: 10, pagatoDaUtenteId: 2, pagatoDaNome: 'Anna', divisione: 'Personale' },
        { ...affitto, id: 11, pagatoDaUtenteId: null, pagatoDaNome: null, divisione: null },
      ]),
    );
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    const righe = [...fixture.nativeElement.querySelectorAll('p.ripartita')].map((p: Element) => p.textContent?.trim());
    expect(righe).toEqual(['Pagato da Mario · diviso in 2', 'Pagato da Anna · solo sua']);
  });

  it('passa al modale le impostazioni della ripartizione', async () => {
    const impostazioni = { attiva: true, dal: '2027-01-01', quote: [] };
    ripartizione.impostazioni.mockResolvedValue(impostazioni);
    const modali = TestBed.inject(ModalController) as unknown as { create: ReturnType<typeof vi.fn> };
    modali.create.mockResolvedValue({
      present: vi.fn(),
      onWillDismiss: vi.fn().mockResolvedValue({ role: 'cancel' }),
    });
    const fixture = TestBed.createComponent(MovimentiPage);
    await stabilizza(fixture);

    await fixture.componentInstance.apri();

    expect(modali.create).toHaveBeenCalledWith(
      expect.objectContaining({ componentProps: expect.objectContaining({ ripartizione: impostazioni }) }),
    );
  });
});
