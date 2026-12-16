import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { FiltriMovimenti, Fornitore } from '../core/modelli';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { FiltriMovimentiComponent } from './filtri-movimenti.component';

const FORNITORI: Fornitore[] = [
  { id: 1, nome: 'Enel', note: null, attiva: true },
  { id: 2, nome: 'Conad', note: null, attiva: false },
];
const VUOTI = { tipo: null, categoriaId: null, modalitaId: null, fornitoreId: null, creatoDa: null };

describe('FiltriMovimentiComponent', () => {
  const modale = { dismiss: vi.fn().mockResolvedValue(true), create: vi.fn() };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [FiltriMovimentiComponent],
      providers: [{ provide: ModalController, useValue: modale }],
    });
  });

  function crea(filtri: FiltriMovimenti = {}) {
    const fixture = TestBed.createComponent(FiltriMovimentiComponent);
    fixture.componentRef.setInput('filtri', filtri);
    fixture.componentRef.setInput('fornitori', FORNITORI);
    fixture.detectChanges();
    return fixture;
  }

  it('parte dai filtri in uso e «Azzera» li toglie', () => {
    const c = crea({ tipo: 'Uscita', fornitoreId: 1 }).componentInstance;
    expect(c.form.getRawValue()).toEqual({ ...VUOTI, tipo: 'Uscita', fornitoreId: 1 });

    c.azzera();

    expect(c.form.getRawValue()).toEqual(VUOTI);
  });

  it('ricerca attiva solo sui campi di anagrafica', () => {
    expect(campiConRicerca(crea())).toEqual(['categoriaId', 'modalitaId', 'fornitoreId']);
  });

  it("il fornitore scelto dall'elenco con ricerca viene applicato", async () => {
    const elenco = { present: vi.fn(), onDidDismiss: vi.fn().mockResolvedValue({ data: 1, role: 'scelta' }) };
    modale.create.mockResolvedValue(elenco);
    const fixture = crea();
    const c = fixture.componentInstance;

    (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('ion-select.fornitore')!.click();
    await vi.waitFor(() => expect(c.form.controls.fornitoreId.value).toBe(1));
    await c.applica();

    const [{ componentProps }] = modale.create.mock.calls[0];
    expect(componentProps.voci.map((v: { testo: string }) => v.testo)).toEqual([
      'Tutti',
      'Enel',
      'Conad (disattivato)',
    ]);
    expect(modale.dismiss).toHaveBeenCalledWith({ ...VUOTI, fornitoreId: 1 }, 'applica');
  });
});
