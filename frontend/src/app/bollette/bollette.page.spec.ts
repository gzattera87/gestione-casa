import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { AlertController, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { CategorieService } from '../anagrafiche/categorie.service';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { RicorrenzeService } from '../anagrafiche/ricorrenze.service';
import { UtenzeService } from '../anagrafiche/utenze.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Bolletta, Esecuzione } from '../core/modelli';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';
import { SERVE_CONNESSIONE } from '../shared/serve-connessione';

import { BollettePage } from './bollette.page';
import { BolletteService } from './bollette.service';

const ANNO = new Date().getFullYear();

const esecuzione = (movimentiCreati: number, bolletteCreate: number): Esecuzione => ({
  movimentiCreati,
  bolletteCreate,
  ricorrenze: [],
});

describe('BollettePage', () => {
  const abitazioneId = signal<number | null>(7);
  const servizio = { elenco: vi.fn() };
  const utenze = { elenco: vi.fn() };
  const modalita = { elenco: vi.fn() };
  const categorie = { elenco: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const modali = { create: vi.fn() };
  let esegui: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    abitazioneId.set(7);
    servizio.elenco.mockReset().mockResolvedValue([]);
    utenze.elenco.mockReset().mockResolvedValue([]);
    modalita.elenco.mockReset().mockResolvedValue([]);
    categorie.elenco.mockReset().mockResolvedValue([]);

    await TestBed.configureTestingModule({
      imports: [BollettePage],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        { provide: BolletteService, useValue: servizio },
        { provide: UtenzeService, useValue: utenze },
        { provide: ModalitaPagamentoService, useValue: modalita },
        { provide: CategorieService, useValue: categorie },
        {
          provide: AbitazioneCorrenteService,
          useValue: { me: signal(null), abitazioni: signal([]), abitazione: signal(null), abitazioneId },
        },
        { provide: ModalController, useValue: modali },
        { provide: AlertController, useValue: { create: vi.fn() } },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();

    esegui = vi.spyOn(TestBed.inject(RicorrenzeService), 'esegui').mockResolvedValue(esecuzione(0, 0));
  });

  async function stabilizza(fixture: ComponentFixture<BollettePage>): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
  }

  it("all'apertura filtra sull'anno corrente", async () => {
    const fixture = TestBed.createComponent(BollettePage);
    await stabilizza(fixture);

    expect(servizio.elenco).toHaveBeenCalledTimes(1);
    expect(servizio.elenco).toHaveBeenCalledWith({ anno: ANNO });
    expect(fixture.componentInstance.filtri().anno).toBe(ANNO);
  });

  it('scegliendo "Tutti gli anni" ricarica senza anno', async () => {
    const fixture = TestBed.createComponent(BollettePage);
    await stabilizza(fixture);

    fixture.componentInstance.filtra({ anno: null });
    await stabilizza(fixture);

    expect(servizio.elenco).toHaveBeenLastCalledWith({ anno: null });
    // Il servizio non invia i filtri nulli: la richiesta è senza anno.
    expect(servizio.elenco).toHaveBeenCalledTimes(2);
  });

  it('al pagamento passa la modalità abituale della categoria di sistema e mostra gli avvisi soglia', async () => {
    const categoria = (id: number, tipo: 'Entrata' | 'Uscita', modalitaPagamentoId: number | null) => ({
      id,
      tipo,
      diSistema: true,
      modalitaPagamentoId,
    });
    categorie.elenco.mockResolvedValue([categoria(1, 'Entrata', 30), categoria(2, 'Uscita', 31)]);
    const avviso = {
      categoriaNome: 'Utenze',
      periodo: 'Mensile',
      speso: 160,
      importoSoglia: 150,
      percentualeRaggiunta: 106,
      superata: true,
    };
    modali.create.mockResolvedValue({
      present: vi.fn(),
      onWillDismiss: vi.fn().mockResolvedValue({ role: 'pagata', data: { avvisiSoglia: [avviso] } }),
    });
    const fixture = TestBed.createComponent(BollettePage);
    await stabilizza(fixture);

    await fixture.componentInstance.paga({ id: 9, utenzaId: 4, importo: 118.6 } as never);
    expect(modali.create).toHaveBeenLastCalledWith(
      expect.objectContaining({
        componentProps: expect.objectContaining({ modalitaAbitualeId: null, modalitaCategoriaId: 31 }),
      }),
    );
    expect(toast.create).toHaveBeenCalledWith(
      expect.objectContaining({
        color: 'warning',
        message: 'Utenze: 160,00 € su 150,00 € questo mese (106%, oltre la soglia)',
      }),
    );

    await fixture.componentInstance.paga({ id: 10, utenzaId: 4, importo: -20 } as never);
    expect(modali.create).toHaveBeenLastCalledWith(
      expect.objectContaining({ componentProps: expect.objectContaining({ modalitaCategoriaId: 30 }) }),
    );
  });

  it('Apertura dalla scheda Bollette: registra le bollette dovute, ricarica e lo segnala, una volta per abitazione', async () => {
    toast.create.mockClear();
    esegui.mockResolvedValue(esecuzione(0, 1));
    const fixture = TestBed.createComponent(BollettePage);
    await stabilizza(fixture);

    expect(esegui).toHaveBeenCalledTimes(1);
    expect(servizio.elenco).toHaveBeenCalledTimes(2);
    expect(toast.create).toHaveBeenCalledWith(
      expect.objectContaining({ color: 'success', message: 'Registrati da ricorrenze: 1 bolletta' }),
    );

    // Riaprire la scheda (o aprire Movimenti) nella stessa sessione non rigenera.
    const seconda = TestBed.createComponent(BollettePage);
    await stabilizza(seconda);
    expect(esegui).toHaveBeenCalledTimes(1);

    abitazioneId.set(8);
    await stabilizza(fixture);
    expect(esegui).toHaveBeenCalledTimes(2);
  });

  it("Indicazione nell'elenco: la bolletta generata da una ricorrenza mostra l'icona della ripetizione", async () => {
    const bolletta = (dati: Partial<Bolletta>) =>
      ({
        id: 1,
        utenzaId: 4,
        utenzaNome: 'Fibra casa',
        utenzaTipo: 'Internet',
        unitaMisura: 'Nessuna',
        periodoDal: `${ANNO}-02-01`,
        periodoAl: `${ANNO}-02-28`,
        importo: 29.9,
        dataScadenza: `${ANNO}-02-01`,
        dataPagamento: null,
        costoUnitario: null,
        stato: 'DaPagare',
        aCredito: false,
        movimentoRicorrenteId: null,
        movimentoRicorrenteNome: null,
        ...dati,
      }) as Bolletta;
    servizio.elenco.mockResolvedValue([
      bolletta({ movimentoRicorrenteId: 5, movimentoRicorrenteNome: 'Internet' }),
      bolletta({ id: 2 }),
    ]);
    const fixture = TestBed.createComponent(BollettePage);
    await stabilizza(fixture);

    const righe = Array.from(fixture.nativeElement.querySelectorAll('ion-item-sliding')) as HTMLElement[];
    expect(righe).toHaveLength(2);
    expect(righe[0].querySelector('ion-icon.ricorrente')?.getAttribute('aria-label')).toBe('Da ricorrenza: Internet');
    expect(righe[1].querySelector('ion-icon.ricorrente')).toBeNull();
  });

  it('mostra "Conguaglio", con la quota quando è indicata', async () => {
    const bolletta = (id: number, dati: Partial<Bolletta>) => ({
      id,
      utenzaId: 1,
      utenzaNome: 'Gas',
      utenzaTipo: 'Gas',
      unitaMisura: 'Smc',
      periodoDal: '2027-01-01',
      periodoAl: '2027-01-31',
      importo: 300,
      dataScadenza: '2027-02-20',
      dataPagamento: null,
      costoUnitario: null,
      stato: 'DaPagare',
      aCredito: false,
      ...dati,
    });
    servizio.elenco.mockResolvedValue([
      bolletta(1, { conguaglio: true, quotaConguaglio: 120 }),
      bolletta(2, { conguaglio: true, quotaConguaglio: null }),
      bolletta(3, { conguaglio: false }),
    ]);
    const fixture = TestBed.createComponent(BollettePage);
    await stabilizza(fixture);

    const righe = Array.from(fixture.nativeElement.querySelectorAll('ion-item-sliding')) as HTMLElement[];
    const chip = righe.map((r) => r.querySelector('ion-chip.conguaglio')?.textContent?.replace(/\s+/g, ' ').trim());
    expect(chip[0]).toMatch(/^Conguaglio .*120/);
    expect(chip.slice(1)).toEqual(['Conguaglio', undefined]);
  });

  it('Azioni che richiedono la rete:offline nuova bolletta e pagamento mostrano "Serve la connessione"', async () => {
    const fixture = TestBed.createComponent(BollettePage);
    await stabilizza(fixture);
    modali.create.mockClear();
    toast.create.mockClear();
    const onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    const sliding = { close: vi.fn() };

    try {
      await fixture.componentInstance.apri();
      await fixture.componentInstance.paga({ id: 9, utenzaId: 4, importo: 118.6 } as never, sliding as never);
    } finally {
      onLine.mockRestore();
    }

    expect(modali.create).not.toHaveBeenCalled();
    expect(sliding.close).toHaveBeenCalled();
    expect(toast.create.mock.calls.map(([o]) => (o as { message: string }).message)).toEqual([
      SERVE_CONNESSIONE,
      SERVE_CONNESSIONE,
    ]);
  });

  describe('apertura del modulo con le anagrafiche pronte', () => {
    const sospesa = <T>() => {
      let concludi!: (valore: T) => void;
      const promessa = new Promise<T>((fine) => (concludi = fine));
      return { promessa, concludi };
    };
    const luce = { id: 4, nome: 'Luce', modalitaPagamentoId: 30 };
    const pagina = () => TestBed.createComponent(BollettePage);
    const proprieta = () =>
      (modali.create.mock.lastCall![0] as { componentProps: Record<string, unknown> }).componentProps;

    beforeEach(() => {
      modali.create.mockReset().mockResolvedValue({
        present: vi.fn(),
        onWillDismiss: vi.fn().mockResolvedValue({ role: 'cancel' }),
      });
    });

    it('«+» prima delle utenze: il modulo si apre una sola volta, con le utenze lette', async () => {
      abitazioneId.set(null);
      const lettura = sospesa<unknown[]>();
      utenze.elenco.mockReturnValue(lettura.promessa);
      const fixture = pagina();
      await stabilizza(fixture);

      const prima = fixture.componentInstance.apri();
      const seconda = fixture.componentInstance.apri();
      abitazioneId.set(7);
      await stabilizza(fixture);
      expect(modali.create).not.toHaveBeenCalled();

      lettura.concludi([luce]);
      await Promise.all([prima, seconda]);

      expect(modali.create).toHaveBeenCalledTimes(1);
      expect(proprieta()['utenze']).toEqual([luce]);
    });

    it('pagamento richiesto subito: attende le modalità e propone quella abituale', async () => {
      const lettura = sospesa<unknown[]>();
      modalita.elenco.mockReturnValue(lettura.promessa);
      utenze.elenco.mockResolvedValue([luce]);
      const fixture = pagina();
      await stabilizza(fixture);

      const apertura = fixture.componentInstance.paga({ id: 9, utenzaId: 4, importo: 10 } as never);
      await stabilizza(fixture);
      expect(modali.create).not.toHaveBeenCalled();
      lettura.concludi([{ id: 30 }]);
      await apertura;

      expect(proprieta()).toEqual(expect.objectContaining({ modalita: [{ id: 30 }], modalitaAbitualeId: 30 }));
    });

    it('cambio di abitazione: propone solo le utenze della nuova, anche se la vecchia arriva dopo', async () => {
      const vecchia = sospesa<unknown[]>();
      const nuova = sospesa<unknown[]>();
      utenze.elenco.mockReturnValueOnce(vecchia.promessa).mockReturnValueOnce(nuova.promessa);
      const fixture = pagina();
      await stabilizza(fixture);
      abitazioneId.set(8);
      await stabilizza(fixture);

      const apertura = fixture.componentInstance.apri();
      nuova.concludi([{ ...luce, id: 5 }]);
      await apertura;
      vecchia.concludi([luce]);
      await stabilizza(fixture);
      await fixture.componentInstance.apri();

      expect(proprieta()['utenze']).toEqual([{ ...luce, id: 5 }]);
    });
  });

  it('ricerca attiva solo sui campi di anagrafica', async () => {
    const fixture = TestBed.createComponent(BollettePage);
    await stabilizza(fixture);

    expect(campiConRicerca(fixture)).toHaveLength(1);
    const campo = fixture.debugElement.query(By.directive(LookupRicercaDirective)).nativeElement as HTMLElement;
    expect(campo.textContent).toContain('Tutte le utenze');
  });
});
