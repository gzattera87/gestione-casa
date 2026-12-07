import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ToastController, type ToggleCustomEvent } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AuthService } from '../core/auth.service';
import { SbloccoBiometricoService } from '../core/sblocco-biometrico.service';

import { ImpostazioniPage } from './impostazioni.page';

describe('ImpostazioniPage: sblocco biometrico', () => {
  const disponibile = signal(false);
  const attivo = signal(false);
  const sblocco = {
    disponibile,
    attivo,
    inizializza: vi.fn().mockResolvedValue(undefined),
    attiva: vi.fn(),
    disattiva: vi.fn().mockResolvedValue(undefined),
  };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };

  beforeEach(async () => {
    disponibile.set(false);
    attivo.set(false);
    sblocco.attiva.mockReset();
    toast.create.mockClear();
    await TestBed.configureTestingModule({
      imports: [ImpostazioniPage],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { esci: vi.fn() } },
        {
          provide: AbitazioneCorrenteService,
          useValue: {
            me: signal(null),
            abitazione: signal(null),
            abitazioni: signal([]),
            abitazioneId: signal(null),
          },
        },
        { provide: SbloccoBiometricoService, useValue: sblocco },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();
  });

  function crea(): { el: HTMLElement; pagina: ImpostazioniPage } {
    const fixture = TestBed.createComponent(ImpostazioniPage);
    fixture.detectChanges();
    return { el: fixture.nativeElement as HTMLElement, pagina: fixture.componentInstance };
  }

  function evento(checked: boolean): { evento: ToggleCustomEvent; target: { checked: boolean } } {
    const target = { checked };
    return { evento: { detail: { checked }, target } as unknown as ToggleCustomEvent, target };
  }

  it('senza biometria disponibile l opzione non c è', () => {
    expect(crea().el.querySelector('ion-toggle.sblocco-biometrico')).toBeNull();
  });

  it('con biometria disponibile mostra l opzione, disattivata', () => {
    disponibile.set(true);
    const toggle = crea().el.querySelector('ion-toggle.sblocco-biometrico') as HTMLIonToggleElement | null;
    expect(toggle).not.toBeNull();
    expect(toggle!.checked).toBe(false);
  });

  it('attivazione riuscita mostra una conferma', async () => {
    sblocco.attiva.mockResolvedValue(true);
    const { evento: e, target } = evento(true);

    await crea().pagina.cambiaSblocco(e);

    expect(target.checked).toBe(true);
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ color: 'success' }));
  });

  it('attivazione annullata riporta l interruttore su off', async () => {
    sblocco.attiva.mockResolvedValue(false);
    const { evento: e, target } = evento(true);

    await crea().pagina.cambiaSblocco(e);

    expect(target.checked).toBe(false);
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ color: 'warning' }));
  });

  it('spegnere l interruttore disattiva lo sblocco', async () => {
    await crea().pagina.cambiaSblocco(evento(false).evento);
    expect(sblocco.disattiva).toHaveBeenCalled();
  });
});
