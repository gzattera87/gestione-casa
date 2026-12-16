import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioniService } from '../abitazioni/abitazioni.service';
import type { Categoria, ImpostazioniDareAvere, RuoloAbitazione } from '../core/modelli';
import { campiConRicerca } from '../shared/lookup-ricerca/testing';

import { DareAvereService } from './dare-avere.service';
import { ImpostazioniDareAverePage } from './impostazioni-dare-avere.page';

const categoria = (id: number, nome: string, tipo: 'Entrata' | 'Uscita', attiva = true) =>
  ({ id, nome, tipo, attiva }) as Categoria;

const CATEGORIE = [
  categoria(1, 'Prestiti', 'Uscita', false),
  categoria(2, 'Varie', 'Uscita'),
  categoria(3, 'Rimborsi ricevuti', 'Entrata'),
  categoria(4, 'Vecchia entrata', 'Entrata', false),
];

const IMPOSTAZIONI: ImpostazioniDareAvere = {
  categoriaDebitiId: 1,
  categoriaDebitiNome: 'Prestiti',
  categoriaDebitiAttiva: false,
  categoriaCreditiId: null,
  categoriaCreditiNome: null,
  categoriaCreditiAttiva: null,
};

describe('ImpostazioniDareAverePage', () => {
  const servizio = { impostazioni: vi.fn(), categorie: vi.fn(), salvaImpostazioni: vi.fn() };
  const abitazioni = { dettaglio: vi.fn() };

  beforeEach(() => {
    vi.clearAllMocks();
    servizio.impostazioni.mockResolvedValue(IMPOSTAZIONI);
    servizio.categorie.mockResolvedValue(CATEGORIE);
    servizio.salvaImpostazioni.mockImplementation((r) => Promise.resolve({ ...IMPOSTAZIONI, ...r }));
    TestBed.configureTestingModule({
      imports: [ImpostazioniDareAverePage],
      providers: [
        provideRouter([]),
        { provide: DareAvereService, useValue: servizio },
        { provide: AbitazioniService, useValue: abitazioni },
        { provide: ModalController, useValue: {} },
        { provide: ToastController, useValue: { create: vi.fn().mockResolvedValue({ present: vi.fn() }) } },
      ],
    });
  });

  async function crea(ruolo: RuoloAbitazione): Promise<ComponentFixture<ImpostazioniDareAverePage>> {
    abitazioni.dettaglio.mockResolvedValue({ id: 7, nome: 'Casa', indirizzo: null, ruolo, numeroMembri: 2 });
    const fixture = TestBed.createComponent(ImpostazioniDareAverePage);
    fixture.componentRef.setInput('id', '7');
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
    return fixture;
  }

  it("l'Amministratore sceglie tra le categorie del tipo giusto e salva", async () => {
    const c = (await crea('Amministratore')).componentInstance;

    // La disattivata compare solo se è quella già configurata.
    expect(c.categorieDebiti().map((x) => x.id)).toEqual([1, 2]);
    expect(c.categorieCrediti().map((x) => x.id)).toEqual([3]);

    c.form.patchValue({ categoriaDebitiId: 2, categoriaCreditiId: 3 });
    await c.salva();

    expect(servizio.salvaImpostazioni).toHaveBeenCalledWith({ categoriaDebitiId: 2, categoriaCreditiId: 3 }, 7);
    expect(c.categorieDebiti().map((x) => x.id)).toEqual([2]);
  });

  it('un Membro vede le categorie in sola lettura', async () => {
    const fixture = await crea('Membro');
    const el = fixture.nativeElement as HTMLElement;

    expect(fixture.componentInstance.form.disabled).toBe(true);
    expect(el.querySelector('ion-note.sola-lettura')).not.toBeNull();
    expect([...el.querySelectorAll('ion-button')].some((b) => b.textContent?.includes('Salva'))).toBe(false);
  });

  it('ricerca attiva solo sui campi di anagrafica', async () => {
    const fixture = await crea('Amministratore');

    expect(campiConRicerca(fixture)).toEqual(['categoriaDebitiId', 'categoriaCreditiId']);
  });
});
