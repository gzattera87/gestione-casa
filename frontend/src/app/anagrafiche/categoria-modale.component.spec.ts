import { TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Categoria } from '../core/modelli';

import { CategoriaModaleComponent } from './categoria-modale.component';
import { CategorieService } from './categorie.service';

const UTENZE: Categoria = {
  id: 5,
  nome: 'Utenze',
  tipo: 'Uscita',
  icona: 'flash',
  colore: '#F9A825',
  ordine: 2,
  diSistema: true,
  attiva: true,
};

describe('CategoriaModaleComponent', () => {
  const servizio = { crea: vi.fn(), modifica: vi.fn() };
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [CategoriaModaleComponent],
      providers: [
        { provide: CategorieService, useValue: servizio },
        { provide: ModalController, useValue: modale },
      ],
    });
  });

  function crea(input: { categoria?: Categoria; tipo?: 'Entrata' | 'Uscita' } = {}) {
    const fixture = TestBed.createComponent(CategoriaModaleComponent);
    if (input.categoria) fixture.componentRef.setInput('categoria', input.categoria);
    if (input.tipo) fixture.componentRef.setInput('tipo', input.tipo);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it('non salva senza nome', async () => {
    const componente = crea();

    await componente.salva();

    expect(servizio.crea).not.toHaveBeenCalled();
    expect(componente.form.controls.nome.touched).toBe(true);
  });

  it('crea la categoria con il tipo proposto e chiude con ruolo salvata', async () => {
    servizio.crea.mockResolvedValue({ id: 9 });
    const componente = crea({ tipo: 'Entrata' });
    componente.form.controls.nome.setValue('  Regali ');

    await componente.salva();

    expect(servizio.crea).toHaveBeenCalledWith(
      expect.objectContaining({ nome: 'Regali', tipo: 'Entrata', attiva: null }),
    );
    expect(modale.dismiss).toHaveBeenCalledWith({ id: 9 }, 'salvata');
  });

  it('per una categoria di sistema blocca tipo e disattivazione', () => {
    const componente = crea({ categoria: UTENZE });

    expect(componente.form.controls.nome.value).toBe('Utenze');
    expect(componente.form.controls.tipo.disabled).toBe(true);
    expect(componente.form.controls.attiva.disabled).toBe(true);
  });

  it("mostra l'errore del server e resta aperta", async () => {
    const { HttpErrorResponse } = await import('@angular/common/http');
    servizio.crea.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { detail: 'Esiste già una categoria "Casa".' } }),
    );
    const componente = crea();
    componente.form.controls.nome.setValue('Casa');

    await componente.salva();

    expect(componente.errore()).toBe('Esiste già una categoria "Casa".');
    expect(modale.dismiss).not.toHaveBeenCalled();
  });
});
