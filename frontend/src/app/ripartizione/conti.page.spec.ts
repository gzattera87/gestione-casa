import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertController, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { SaldiRipartizione } from '../core/modelli';

import { ContiPage } from './conti.page';
import { RegolamentoModaleComponent } from './regolamento-modale.component';
import { RipartizioneService } from './ripartizione.service';

const SALDI: SaldiRipartizione = {
  al: null,
  membri: [
    {
      utenteId: 1,
      nome: 'Mario',
      exMembro: false,
      pagato: 600,
      dovuto: 480,
      regolatoDato: 0,
      regolatoRicevuto: 0,
      saldo: 120,
    },
    {
      utenteId: 2,
      nome: 'Anna',
      exMembro: false,
      pagato: 360,
      dovuto: 480,
      regolatoDato: 0,
      regolatoRicevuto: 0,
      saldo: -120,
    },
    { utenteId: 3, nome: 'Luca', exMembro: true, pagato: 0, dovuto: 0, regolatoDato: 0, regolatoRicevuto: 0, saldo: 0 },
  ],
  trasferimenti: [{ daUtenteId: 2, daNome: 'Anna', aUtenteId: 1, aNome: 'Mario', importo: 120 }],
};

describe('ContiPage', () => {
  const servizio = {
    impostazioni: vi.fn(),
    saldi: vi.fn(),
    regolamenti: vi.fn(),
    dettaglio: vi.fn(),
    eliminaRegolamento: vi.fn(),
  };
  const modali = { create: vi.fn() };
  const modale = { present: vi.fn(), onWillDismiss: vi.fn() };

  beforeEach(async () => {
    vi.clearAllMocks();
    servizio.impostazioni.mockResolvedValue({ attiva: true, dal: '2027-01-01', quote: [] });
    servizio.saldi.mockResolvedValue(SALDI);
    servizio.regolamenti.mockResolvedValue([]);
    servizio.dettaglio.mockResolvedValue({
      utenteId: 2,
      nome: 'Anna',
      anno: 2027,
      mese: 1,
      uscite: [],
      pagato: 0,
      dovuto: 0,
    });
    modali.create.mockResolvedValue(modale);
    modale.onWillDismiss.mockResolvedValue({ role: 'cancel' });

    await TestBed.configureTestingModule({
      imports: [ContiPage],
      providers: [
        provideRouter([]),
        { provide: RipartizioneService, useValue: servizio },
        { provide: AbitazioneCorrenteService, useValue: { abitazioneId: signal(7) } },
        { provide: ModalController, useValue: modali },
        { provide: AlertController, useValue: { create: vi.fn() } },
        { provide: ToastController, useValue: { create: vi.fn().mockResolvedValue({ present: vi.fn() }) } },
      ],
    }).compileComponents();
  });

  async function crea(): Promise<ComponentFixture<ContiPage>> {
    const fixture = TestBed.createComponent(ContiPage);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
    return fixture;
  }

  it('mostra i saldi colorati e i trasferimenti suggeriti', async () => {
    const fixture = await crea();
    const el = fixture.nativeElement as HTMLElement;

    const saldi = [...el.querySelectorAll('ion-item.saldo ion-text')];
    expect(saldi.map((s) => s.getAttribute('ng-reflect-color') ?? (s as HTMLIonTextElement).color)).toEqual([
      'success',
      'danger',
      'medium',
    ]);
    expect(el.querySelector('ion-item.saldo ion-badge')?.textContent).toContain('ex membro');
    expect(el.querySelector('ion-item.trasferimento')?.textContent).toContain('Anna deve');
    expect(el.querySelector('ion-item.trasferimento')?.textContent).toContain('a Mario');
  });

  it('Da trasferimento suggerito', async () => {
    modale.onWillDismiss.mockResolvedValue({ role: 'salvato' });
    const fixture = await crea();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('ion-button.regola')!.click();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));

    expect(modali.create).toHaveBeenCalledWith({
      component: RegolamentoModaleComponent,
      componentProps: {
        regolamento: null,
        proposta: { daUtenteId: 2, aUtenteId: 1, importo: 120 },
        persone: [
          { utenteId: 1, nome: 'Mario' },
          { utenteId: 2, nome: 'Anna' },
          { utenteId: 3, nome: 'Luca' },
        ],
      },
    });
    // Dopo il salvataggio i saldi si ricaricano.
    expect(servizio.saldi).toHaveBeenCalledTimes(2);
  });

  it('toccando un membro mostra il dettaglio del mese', async () => {
    const fixture = await crea();

    fixture.componentInstance.seleziona(SALDI.membri[1]);
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();

    const oggi = new Date();
    expect(servizio.dettaglio).toHaveBeenCalledWith(2, oggi.getFullYear(), oggi.getMonth() + 1);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Nessuna spesa divisa in questo mese.');
  });
});
