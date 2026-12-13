import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertController, type IonItemSliding, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { ListaSpesaRiepilogo } from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { ConnettivitaService } from '../core/offline/connettivita.service';

import { ListeSpesaPage } from './liste-spesa.page';
import { ListeSpesaService } from './liste-spesa.service';

const SUPERMERCATO: ListaSpesaRiepilogo = { id: 1, nome: 'Supermercato', daAcquistare: 3, totale: 5 };

describe('ListeSpesaPage', () => {
  const servizio = { elencoConOrigine: vi.fn(), crea: vi.fn(), rinomina: vi.fn(), elimina: vi.fn() };
  const toast = { create: vi.fn() };
  const alert = { create: vi.fn() };
  const sliding = { close: vi.fn() } as unknown as IonItemSliding;

  beforeEach(() => {
    vi.clearAllMocks();
    servizio.elencoConOrigine.mockResolvedValue({ dati: [SUPERMERCATO], origine: 'server', salvatoIl: null });
    toast.create.mockResolvedValue({ present: vi.fn() });
    alert.create.mockResolvedValue({
      present: vi.fn(),
      onDidDismiss: () => Promise.resolve({ role: 'confirm', data: { values: { nome: ' Ferramenta ' } } }),
    });
    TestBed.configureTestingModule({
      imports: [ListeSpesaPage],
      providers: [
        provideRouter([]),
        { provide: ListeSpesaService, useValue: servizio },
        {
          provide: AbitazioneCorrenteService,
          useValue: { abitazioneId: signal(7), abitazioni: signal([]), abitazione: signal(null) },
        },
        { provide: ConnettivitaService, useValue: { online: signal(true) } },
        { provide: AlertController, useValue: alert },
        { provide: ToastController, useValue: toast },
      ],
    });
    // L'intestazione ha componenti con servizi propri, non interessanti qui.
    TestBed.overrideComponent(ListeSpesaPage, { set: { schemas: [] } });
  });

  afterEach(() => vi.restoreAllMocks());

  async function stabilizza(fixture: ComponentFixture<ListeSpesaPage>): Promise<HTMLElement> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('mostra ogni lista con gli articoli da acquistare sul totale', async () => {
    const el = await stabilizza(TestBed.createComponent(ListeSpesaPage));

    expect(el.querySelector('ion-item.lista h2')?.textContent).toContain('Supermercato');
    expect(el.querySelector('ion-item.lista p')?.textContent).toContain('3 da acquistare su 5');
    expect(el.querySelector('.banner-cache')).toBeNull();
  });

  it('crea una lista con il nome scritto e ricarica', async () => {
    const fixture = TestBed.createComponent(ListeSpesaPage);
    await stabilizza(fixture);

    await fixture.componentInstance.nuova();

    expect(servizio.crea).toHaveBeenCalledWith('Ferramenta');
    expect(servizio.elencoConOrigine).toHaveBeenCalledTimes(2);
  });

  it('mostra il messaggio del server per un nome duplicato', async () => {
    const detail = 'Esiste già una lista con questo nome.';
    servizio.rinomina.mockRejectedValue(new HttpErrorResponse({ status: 409, error: { detail } }));
    const fixture = TestBed.createComponent(ListeSpesaPage);
    await stabilizza(fixture);

    await fixture.componentInstance.rinomina(SUPERMERCATO, sliding);

    expect(toast.create.mock.calls[0][0].message).toBe(detail);
  });

  it('offline mostra la data dei dati salvati', async () => {
    servizio.elencoConOrigine.mockResolvedValue({
      dati: [SUPERMERCATO],
      origine: 'cache',
      salvatoIl: '2026-12-08T10:37:00',
    });

    const el = await stabilizza(TestBed.createComponent(ListeSpesaPage));

    expect(el.querySelector('.banner-cache')?.textContent).toContain('Offline · dati del 08/12 alle 10:37');
  });

  it('senza dati salvati dice che non sono disponibili', async () => {
    servizio.elencoConOrigine.mockRejectedValue(new DatiNonDisponibiliOffline());

    const el = await stabilizza(TestBed.createComponent(ListeSpesaPage));

    expect(el.textContent).toContain('Dati non disponibili offline');
    expect(el.textContent).not.toContain('Nessuna lista');
  });

  it('offline blocca creazione, rinomina ed eliminazione', async () => {
    const fixture = TestBed.createComponent(ListeSpesaPage);
    await stabilizza(fixture);
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);

    await fixture.componentInstance.nuova();
    await fixture.componentInstance.rinomina(SUPERMERCATO, sliding);
    await fixture.componentInstance.elimina(SUPERMERCATO, sliding);

    expect(alert.create).not.toHaveBeenCalled();
    expect(servizio.crea).not.toHaveBeenCalled();
    expect(servizio.rinomina).not.toHaveBeenCalled();
    expect(servizio.elimina).not.toHaveBeenCalled();
    expect(toast.create.mock.calls.map((c) => c[0].message)).toEqual(Array(3).fill('Serve la connessione'));
  });
});
