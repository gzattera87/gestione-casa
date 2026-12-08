import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import { CodaMovimentiService } from '../../core/offline/coda-movimenti.service';
import { ConnettivitaService } from '../../core/offline/connettivita.service';
import { SincronizzazioneService } from '../../core/offline/sincronizzazione.service';
import { StatoSincronizzazioneService } from '../../core/offline/stato-sincronizzazione.service';

import { PannelloCodaComponent } from './pannello-coda.component';
import { StatoOfflineComponent } from './stato-offline.component';

describe('StatoOfflineComponent', () => {
  const online = signal(true);
  const numero = signal(0);
  const operazioni = signal<unknown[]>([]);
  const presenta = vi.fn();
  const modali = { create: vi.fn(async () => ({ present: presenta })), dismiss: vi.fn() };
  const sincronizza = vi.fn().mockResolvedValue(undefined);

  beforeEach(() => {
    vi.clearAllMocks();
    online.set(true);
    numero.set(0);
    TestBed.configureTestingModule({
      imports: [StatoOfflineComponent],
      providers: [
        { provide: ConnettivitaService, useValue: { online } },
        { provide: CodaMovimentiService, useValue: { numero, operazioni } },
        { provide: ModalController, useValue: modali },
        { provide: SincronizzazioneService, useValue: { sincronizza } },
      ],
    });
  });

  /** Testo di ciascun chip mostrato. */
  function testo(): string[] {
    const fixture = TestBed.createComponent(StatoOfflineComponent);
    fixture.detectChanges();
    return [...(fixture.nativeElement as HTMLElement).querySelectorAll('ion-chip')].map(
      (c) => c.textContent?.trim() ?? '',
    );
  }

  it('Indicatori: offline con 2 movimenti in coda mostra "Offline" e "2 da sincronizzare"', () => {
    online.set(false);
    numero.set(2);

    expect(testo()).toEqual(['Offline', '2 da sincronizzare']);
  });

  it('online e senza coda non mostra nulla', () => {
    expect(testo()).toEqual([]);
  });

  it('online con coda mostra solo il numero, con lo spinner durante l’invio', () => {
    numero.set(1);
    TestBed.inject(StatoSincronizzazioneService).inCorso.set(true);
    const fixture = TestBed.createComponent(StatoOfflineComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.textContent?.trim()).toBe('1 da sincronizzare');
    expect(el.querySelector('ion-spinner')).not.toBeNull();
  });

  it('il chip della coda apre il pannello, che sincronizza su richiesta', async () => {
    numero.set(1);
    const fixture = TestBed.createComponent(StatoOfflineComponent);
    fixture.detectChanges();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('ion-chip.da-sincronizzare')!.click();
    await fixture.whenStable();
    expect(modali.create).toHaveBeenCalledWith({ component: PannelloCodaComponent });
    expect(presenta).toHaveBeenCalled();

    const pannello = TestBed.createComponent(PannelloCodaComponent).componentInstance;
    await pannello.sincronizzaOra();
    expect(sincronizza).toHaveBeenCalledTimes(1);
  });
});
