import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertController, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { CategorieService } from '../anagrafiche/categorie.service';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { UtenzeService } from '../anagrafiche/utenze.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { SERVE_CONNESSIONE } from '../shared/serve-connessione';

import { BollettePage } from './bollette.page';
import { BolletteService } from './bollette.service';

const ANNO = new Date().getFullYear();

describe('BollettePage', () => {
  const abitazioneId = signal<number | null>(7);
  const servizio = { elenco: vi.fn() };
  const utenze = { elenco: vi.fn() };
  const modalita = { elenco: vi.fn() };
  const categorie = { elenco: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const modali = { create: vi.fn() };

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

  it('Azioni che richiedono la rete: offline nuova bolletta e pagamento mostrano "Serve la connessione"', async () => {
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
});
