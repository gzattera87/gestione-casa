import { HttpErrorResponse } from '@angular/common/http';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { VoceDareAvere } from '../core/modelli';
import { oggiIso } from '../movimenti/importi';

import { DareAvereService } from './dare-avere.service';
import { VoceModaleComponent } from './voce-modale.component';

const VOCE = {
  id: 4,
  tipo: 'Credito',
  controparte: 'Luca',
  importo: 35,
  data: '2027-02-05',
  descrizione: 'Cena pizzeria',
  saldata: false,
} as VoceDareAvere;

describe('VoceModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn(), controparti: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    servizio.crea.mockResolvedValue({ id: 1 });
    servizio.modifica.mockResolvedValue({ id: 4 });
    servizio.controparti.mockResolvedValue(['Luca', 'Lucia']);
    TestBed.configureTestingModule({
      imports: [VoceModaleComponent],
      providers: [
        { provide: DareAvereService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(voce: VoceDareAvere | null = null): ComponentFixture<VoceModaleComponent> {
    const fixture = TestBed.createComponent(VoceModaleComponent);
    fixture.componentRef.setInput('voce', voce);
    fixture.detectChanges();
    return fixture;
  }

  it('non salva senza controparte o con un importo non valido', async () => {
    const c = crea().componentInstance;
    expect(c.form.controls.data.value).toBe(oggiIso());

    c.form.patchValue({ controparte: '   ', importo: '10' });
    await c.salva();
    expect(c.errore()).toContain('controparte');

    c.form.patchValue({ controparte: 'Paolo', importo: '0' });
    await c.salva();
    expect(c.errore()).toContain('importo maggiore di zero');

    c.form.patchValue({ importo: '1,005' });
    await c.salva();
    expect(servizio.crea).not.toHaveBeenCalled();
  });

  it('crea la voce e chiude con ruolo salvata', async () => {
    const c = crea().componentInstance;
    c.form.patchValue({ controparte: ' Paolo ', importo: '50,00', data: '2027-02-01' });

    await c.salva();

    expect(servizio.crea).toHaveBeenCalledWith({
      tipo: 'Debito',
      controparte: 'Paolo',
      importo: 50,
      data: '2027-02-01',
      descrizione: null,
    });
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 1 }, 'salvata');
  });

  it('in modifica parte dai dati della voce', async () => {
    const c = crea(VOCE).componentInstance;
    c.form.patchValue({ importo: '32,50' });

    await c.salva();

    expect(servizio.modifica).toHaveBeenCalledWith(4, {
      tipo: 'Credito',
      controparte: 'Luca',
      importo: 32.5,
      data: '2027-02-05',
      descrizione: 'Cena pizzeria',
    });
  });

  it('suggerisce le controparti già usate e compila quella scelta', async () => {
    const fixture = crea();
    const c = fixture.componentInstance;

    await c.cerca('Lu');
    fixture.detectChanges();

    expect(servizio.controparti).toHaveBeenCalledWith('Lu');
    const voci = [...(fixture.nativeElement as HTMLElement).querySelectorAll('ion-item.suggerimento')];
    expect(voci.map((v) => v.textContent?.trim())).toEqual(['Luca', 'Lucia']);

    c.scegli('Luca');
    expect(c.form.controls.controparte.value).toBe('Luca');
    expect(c.suggerimenti()).toEqual([]);

    await c.cerca('  ');
    expect(servizio.controparti).toHaveBeenCalledTimes(1);
  });

  it('mostra il messaggio del server se la voce è stata saldata nel frattempo', async () => {
    const detail = 'La voce è saldata: per modificarla annulla prima il saldo.';
    servizio.modifica.mockRejectedValue(new HttpErrorResponse({ status: 409, error: { detail } }));
    const c = crea(VOCE).componentInstance;

    await c.salva();

    expect(c.errore()).toBe(detail);
    expect(modale.dismiss).not.toHaveBeenCalled();
  });
});
