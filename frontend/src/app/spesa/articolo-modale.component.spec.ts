import { HttpErrorResponse } from '@angular/common/http';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { ArticoloSpesa } from '../core/modelli';

import { ArticoloModaleComponent } from './articolo-modale.component';
import { ListeSpesaService } from './liste-spesa.service';

describe('ArticoloModaleComponent', () => {
  const servizio = { aggiungiArticolo: vi.fn(), modificaArticolo: vi.fn() };
  const modale = { dismiss: vi.fn() };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [ArticoloModaleComponent],
      providers: [
        { provide: ListeSpesaService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(input: Record<string, unknown> = {}): ComponentFixture<ArticoloModaleComponent> {
    const fixture = TestBed.createComponent(ArticoloModaleComponent);
    fixture.componentRef.setInput('listaId', 5);
    for (const [nome, valore] of Object.entries(input)) {
      fixture.componentRef.setInput(nome, valore);
    }
    fixture.detectChanges();
    return fixture;
  }

  it('aggiunge un articolo senza spazi ai lati e con le parti vuote a null', async () => {
    const { componentInstance: modaleArticolo } = crea({ nomeIniziale: 'Latte' });
    modaleArticolo.form.patchValue({ quantita: ' 2 l ', nota: '  ' });

    await modaleArticolo.salva();

    expect(servizio.aggiungiArticolo).toHaveBeenCalledWith(5, { nome: 'Latte', quantita: '2 l', nota: null });
    expect(modale.dismiss).toHaveBeenCalledWith(undefined, 'salvato');
  });

  it('modifica un articolo esistente', async () => {
    const articolo = { id: 9, nome: 'Latte', quantita: '1 l', nota: null } as ArticoloSpesa;
    const { componentInstance: modaleArticolo } = crea({ articolo });
    expect(modaleArticolo.form.getRawValue()).toEqual({ nome: 'Latte', quantita: '1 l', nota: '' });

    await modaleArticolo.salva();

    expect(servizio.modificaArticolo).toHaveBeenCalledWith(5, 9, { nome: 'Latte', quantita: '1 l', nota: null });
  });

  it.each([
    [{ nome: '   ' }, 'nome'],
    [{ nome: 'a'.repeat(81) }, 'nome'],
    [{ nome: 'Latte', quantita: 'q'.repeat(31) }, 'quantità'],
    [{ nome: 'Latte', nota: 'n'.repeat(201) }, 'nota'],
  ])('non salva con un campo non valido (%#)', async (valori, campo) => {
    const { componentInstance: modaleArticolo } = crea();
    modaleArticolo.form.patchValue(valori);

    await modaleArticolo.salva();

    expect(servizio.aggiungiArticolo).not.toHaveBeenCalled();
    expect(modaleArticolo.errore()).toContain(campo);
  });

  it('mostra il messaggio di articolo già in lista e resta aperta', async () => {
    const detail = 'Latte è già nella lista.';
    servizio.aggiungiArticolo.mockRejectedValue(new HttpErrorResponse({ status: 409, error: { detail } }));
    const fixture = crea({ nomeIniziale: 'latte' });

    await fixture.componentInstance.salva();
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain(detail);
    expect(modale.dismiss).not.toHaveBeenCalled();
  });
});
