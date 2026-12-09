import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ToastController, type SelectCustomEvent, type ToggleCustomEvent } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { DispositivoNotifiche, PreferenzeNotifiche } from '../core/modelli';
import { NotificheService, type StatoNotifiche } from '../core/notifiche.service';

import { NotificheImpostazioniComponent } from './notifiche-impostazioni.component';

const TELEFONO: DispositivoNotifiche = {
  id: 1,
  piattaforma: 'Web',
  descrizione: 'Chrome su Android',
  ultimoUsoIl: '2027-01-10T08:00:00Z',
};

// promemoria-scadenze — Attivazione, Disattivazione, Preferenze per abitazione (Impostazioni → Notifiche).
describe('NotificheImpostazioniComponent', () => {
  const stato = signal<StatoNotifiche>('disattive');
  const notifiche = {
    stato,
    inizializza: vi.fn(),
    attiva: vi.fn(),
    disattiva: vi.fn(),
    inviaProva: vi.fn(),
    dispositivi: vi.fn(),
    eliminaDispositivo: vi.fn(),
    preferenze: vi.fn(),
    salvaPreferenze: vi.fn(),
  };
  const toast = { create: vi.fn() };

  beforeEach(async () => {
    stato.set('disattive');
    notifiche.inizializza.mockReset().mockResolvedValue(undefined);
    notifiche.attiva.mockReset();
    notifiche.disattiva.mockReset().mockResolvedValue(undefined);
    notifiche.inviaProva.mockReset();
    notifiche.dispositivi.mockReset().mockResolvedValue([TELEFONO]);
    notifiche.eliminaDispositivo.mockReset().mockResolvedValue(undefined);
    notifiche.preferenze.mockReset().mockResolvedValue({ promemoriaBollette: true, giorniPreavviso: 3 });
    notifiche.salvaPreferenze.mockReset().mockImplementation(async (p: PreferenzeNotifiche) => p);
    toast.create.mockReset().mockResolvedValue({ present: vi.fn() });

    await TestBed.configureTestingModule({
      imports: [NotificheImpostazioniComponent],
      providers: [
        { provide: NotificheService, useValue: notifiche },
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            abitazioneId: signal(7),
            abitazione: signal({ id: 7, nome: 'Casa Milano', ruolo: 'Amministratore' }),
          },
        },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();
  });

  async function crea(): Promise<{
    el: HTMLElement;
    componente: NotificheImpostazioniComponent;
    aggiorna: () => void;
  }> {
    const fixture = TestBed.createComponent(NotificheImpostazioniComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return {
      el: fixture.nativeElement as HTMLElement,
      componente: fixture.componentInstance,
      aggiorna: () => fixture.detectChanges(),
    };
  }

  const testoStato = (el: HTMLElement): string => el.querySelector('.stato-notifiche')?.textContent ?? '';
  const messaggiToast = (): string[] => toast.create.mock.calls.map(([o]) => (o as { message: string }).message);

  describe('stati del dispositivo', () => {
    it('disattive: offre "Attiva notifiche"', async () => {
      const { el } = await crea();
      expect(el.querySelector('ion-button.attiva')?.textContent).toContain('Attiva notifiche');
      expect(el.querySelector('ion-button.prova')).toBeNull();
    });

    it('attive: lo dice e offre prova e disattivazione', async () => {
      stato.set('attive');
      const { el } = await crea();
      expect(testoStato(el)).toContain('Notifiche attive su questo dispositivo');
      expect(el.querySelector('ion-button.prova')).not.toBeNull();
      expect(el.querySelector('ion-button.disattiva')).not.toBeNull();
    });

    it('bloccate: spiega come riabilitarle, senza pulsante di attivazione', async () => {
      stato.set('bloccate');
      const { el } = await crea();
      expect(testoStato(el)).toContain('impostazioni del sito');
      expect(el.querySelector('ion-button.attiva')).toBeNull();
    });

    it('iPhone senza app installata: spiega di aggiungerla alla schermata Home', async () => {
      stato.set('installa-app');
      const { el } = await crea();
      expect(testoStato(el)).toContain('Aggiungi alla schermata Home');
      expect(el.querySelector('ion-button.attiva')).toBeNull();
    });

    it('browser non supportato', async () => {
      stato.set('non-supportate');
      const { el } = await crea();
      expect(testoStato(el)).toContain('non supporta');
    });
  });

  describe('azioni', () => {
    it('attivazione riuscita: conferma e ricarica i dispositivi', async () => {
      notifiche.attiva.mockImplementation(async () => {
        stato.set('attive');
        return 'attive';
      });
      const { componente } = await crea();

      await componente.attiva();

      expect(messaggiToast()).toContain('Notifiche attive su questo dispositivo.');
      expect(notifiche.dispositivi).toHaveBeenCalledTimes(2);
    });

    it('permesso negato: nessun messaggio di successo', async () => {
      notifiche.attiva.mockResolvedValue('permesso-negato');
      const { componente } = await crea();

      await componente.attiva();

      expect(messaggiToast()).toEqual([]);
    });

    it('notifica di prova', async () => {
      notifiche.inviaProva.mockResolvedValue({ inviati: 2, falliti: 0 });
      const { componente } = await crea();

      await componente.prova();

      expect(messaggiToast()).toEqual(['Notifica di prova inviata a 2 dispositivi.']);
    });

    it('elenco dei dispositivi con rimozione', async () => {
      const { el, componente, aggiorna } = await crea();
      expect(el.querySelector('.dispositivi')?.textContent).toContain('Chrome su Android');

      await componente.elimina(TELEFONO);
      aggiorna();

      expect(notifiche.eliminaDispositivo).toHaveBeenCalledWith(1);
      expect(el.querySelector('.dispositivi')).toBeNull();
    });
  });

  describe("preferenze dell'abitazione corrente", () => {
    it('mostra promemoria e preavviso di Casa Milano', async () => {
      const { el } = await crea();
      expect(el.querySelector('ion-toggle.promemoria-bollette')?.textContent).toContain('Casa Milano');
      expect((el.querySelector('ion-select.preavviso') as HTMLIonSelectElement).value).toBe(3);
    });

    it('cambia il preavviso a 7 giorni', async () => {
      const { componente } = await crea();

      await componente.cambiaPreavviso({ detail: { value: 7 } } as SelectCustomEvent<7>);

      expect(notifiche.salvaPreferenze).toHaveBeenCalledWith({ promemoriaBollette: true, giorniPreavviso: 7 });
      expect(componente.preferenze()).toEqual({ promemoriaBollette: true, giorniPreavviso: 7 });
    });

    it('disattivare i promemoria nasconde il preavviso; un errore ripristina il valore', async () => {
      const { el, componente, aggiorna } = await crea();
      await componente.cambiaPromemoria({ detail: { checked: false } } as ToggleCustomEvent);
      aggiorna();
      expect(el.querySelector('ion-select.preavviso')).toBeNull();

      notifiche.salvaPreferenze.mockRejectedValue(new Error('rete'));
      await componente.cambiaPromemoria({ detail: { checked: true } } as ToggleCustomEvent);

      expect(componente.preferenze()?.promemoriaBollette).toBe(false);
      expect(toast.create).toHaveBeenCalled();
    });
  });
});
