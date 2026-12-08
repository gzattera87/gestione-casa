import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioniService } from '../abitazioni/abitazioni.service';
import type { ImpostazioniRipartizione, RuoloAbitazione } from '../core/modelli';

import { ImpostazioniRipartizionePage, leggiPeso } from './impostazioni-ripartizione.page';
import { RipartizioneService } from './ripartizione.service';

const IMPOSTAZIONI: ImpostazioniRipartizione = {
  attiva: true,
  dal: '2027-01-01',
  quote: [
    { utenteId: 1, nome: 'Mario', peso: 1, percentuale: 50 },
    { utenteId: 2, nome: 'Anna', peso: 1, percentuale: 50 },
  ],
};

describe('ImpostazioniRipartizionePage', () => {
  const servizio = { impostazioni: vi.fn(), salvaImpostazioni: vi.fn() };
  const abitazioni = { dettaglio: vi.fn() };

  beforeEach(async () => {
    vi.clearAllMocks();
    servizio.impostazioni.mockResolvedValue(IMPOSTAZIONI);
    servizio.salvaImpostazioni.mockImplementation((r) =>
      Promise.resolve({ ...IMPOSTAZIONI, ...r, quote: IMPOSTAZIONI.quote }),
    );

    await TestBed.configureTestingModule({
      imports: [ImpostazioniRipartizionePage],
      providers: [
        provideRouter([]),
        { provide: RipartizioneService, useValue: servizio },
        { provide: AbitazioniService, useValue: abitazioni },
        { provide: ToastController, useValue: { create: vi.fn().mockResolvedValue({ present: vi.fn() }) } },
      ],
    }).compileComponents();
  });

  async function crea(ruolo: RuoloAbitazione): Promise<ComponentFixture<ImpostazioniRipartizionePage>> {
    abitazioni.dettaglio.mockResolvedValue({ id: 7, nome: 'Casa', indirizzo: null, ruolo, numeroMembri: 2 });
    const fixture = TestBed.createComponent(ImpostazioniRipartizionePage);
    fixture.componentRef.setInput('id', '7');
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
    return fixture;
  }

  it("l'Amministratore imposta 60/40 con l'anteprima in percentuale e salva", async () => {
    const fixture = await crea('Amministratore');
    const c = fixture.componentInstance;
    expect(c.percentuali()).toEqual({ 1: 50, 2: 50 });

    c.pesi.controls['1'].setValue('3');
    c.pesi.controls['2'].setValue('2');
    expect(c.percentuali()).toEqual({ 1: 60, 2: 40 });

    await c.salva();
    expect(servizio.salvaImpostazioni).toHaveBeenCalledWith(
      {
        attiva: true,
        dal: '2027-01-01',
        quote: [
          { utenteId: 1, peso: 3 },
          { utenteId: 2, peso: 2 },
        ],
      },
      7,
    );
  });

  it('tutti i pesi a zero non si salvano', async () => {
    const c = (await crea('Amministratore')).componentInstance;
    c.pesi.controls['1'].setValue('0');
    c.pesi.controls['2'].setValue('0');

    await c.salva();

    expect(c.errore()).toContain('maggiore di zero');
    expect(servizio.salvaImpostazioni).not.toHaveBeenCalled();
  });

  it('un Membro vede le impostazioni in sola lettura', async () => {
    const fixture = await crea('Membro');
    const c = fixture.componentInstance;
    const el = fixture.nativeElement as HTMLElement;

    expect(c.form.disabled).toBe(true);
    expect(c.pesi.disabled).toBe(true);
    expect(el.querySelector('ion-note.sola-lettura')).not.toBeNull();
    expect([...el.querySelectorAll('ion-button')].some((b) => b.textContent?.includes('Salva'))).toBe(false);
  });
});

describe('leggiPeso', () => {
  it('accetta interi da 0 a 100', () => {
    expect(leggiPeso('0')).toBe(0);
    expect(leggiPeso(' 60 ')).toBe(60);
    expect(leggiPeso(100)).toBe(100);
    expect(leggiPeso('101')).toBeNull();
    expect(leggiPeso('1,5')).toBeNull();
    expect(leggiPeso('')).toBeNull();
  });
});
