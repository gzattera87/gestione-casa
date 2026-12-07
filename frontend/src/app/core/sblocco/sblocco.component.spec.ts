import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../abitazione-corrente.service';
import { SbloccoBiometricoService } from '../sblocco-biometrico.service';

import { SbloccoComponent } from './sblocco.component';

describe('SbloccoComponent', () => {
  const bloccato = signal(false);
  const servizio = { bloccato, sblocca: vi.fn(), esci: vi.fn() };
  const abitazioneCorrente = { reimposta: vi.fn().mockResolvedValue(undefined) };

  beforeEach(async () => {
    bloccato.set(false);
    servizio.sblocca.mockReset();
    servizio.esci.mockReset().mockImplementation(async () => bloccato.set(false));
    await TestBed.configureTestingModule({
      imports: [SbloccoComponent],
      providers: [
        provideRouter([]),
        { provide: SbloccoBiometricoService, useValue: servizio },
        { provide: AbitazioneCorrenteService, useValue: abitazioneCorrente },
      ],
    }).compileComponents();
  });

  async function crea(): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(SbloccoComponent);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function pulsanti(el: HTMLElement): string[] {
    return Array.from(el.querySelectorAll('ion-button')).map((b) => b.textContent?.trim() ?? '');
  }

  it('non mostra nulla se l app non è bloccata', async () => {
    const el = await crea();
    expect(el.querySelector('.sblocco')).toBeNull();
    expect(servizio.sblocca).not.toHaveBeenCalled();
  });

  it('quando l app si blocca chiede subito la biometria', async () => {
    servizio.sblocca.mockImplementation(async () => {
      bloccato.set(false);
      return true;
    });
    bloccato.set(true);
    const el = await crea();

    expect(servizio.sblocca).toHaveBeenCalledTimes(1);
    expect(el.querySelector('.sblocco')).toBeNull();
  });

  it('se la verifica fallisce mostra Riprova ed Esci', async () => {
    servizio.sblocca.mockResolvedValue(false);
    bloccato.set(true);
    const el = await crea();

    await vi.waitFor(() => expect(el.querySelector('[role=alert]')?.textContent).toContain('Verifica non riuscita'));
    expect(pulsanti(el)).toEqual(['Riprova', 'Esci e accedi con Google']);
  });

  it('Esci chiude la sessione e porta al login', async () => {
    servizio.sblocca.mockResolvedValue(false);
    bloccato.set(true);
    const navigazione = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const el = await crea();

    (el.querySelectorAll('ion-button')[1] as HTMLElement).click();
    await vi.waitFor(() => expect(navigazione).toHaveBeenCalledWith('/login', { replaceUrl: true }));

    expect(servizio.esci).toHaveBeenCalled();
    expect(abitazioneCorrente.reimposta).toHaveBeenCalled();
  });
});
