import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { CategoriaUtenza } from '../core/modelli';
import { ConnettivitaService } from '../core/offline/connettivita.service';

import { CategorieUtenzaPage } from './categorie-utenza.page';
import { CategorieUtenzaService } from './categorie-utenza.service';

const categoria = (id: number, nome: string, attiva = true): CategoriaUtenza => ({ id, nome, attiva });

describe('CategorieUtenzaPage', () => {
  const servizio = { elenco: vi.fn(), elimina: vi.fn(), modifica: vi.fn() };
  const modali = { create: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const online = signal(true);
  let onLine: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    vi.clearAllMocks();
    online.set(true);
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    servizio.elenco.mockResolvedValue([categoria(1, 'Servizi'), categoria(2, 'Spesa energetica', false)]);

    await TestBed.configureTestingModule({
      imports: [CategorieUtenzaPage],
      providers: [
        provideRouter([]),
        { provide: CategorieUtenzaService, useValue: servizio },
        { provide: AbitazioneCorrenteService, useValue: { abitazioneId: signal<number | null>(7) } },
        { provide: ConnettivitaService, useValue: { online } },
        { provide: ModalController, useValue: modali },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();
  });

  afterEach(() => onLine.mockRestore());

  async function crea(): Promise<ComponentFixture<CategorieUtenzaPage>> {
    const fixture = TestBed.createComponent(CategorieUtenzaPage);
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
    return fixture;
  }

  const nomi = (fixture: ComponentFixture<CategorieUtenzaPage>): string[] =>
    Array.from(fixture.nativeElement.querySelectorAll('.categoria-utenza h2') as NodeListOf<HTMLElement>).map((h) =>
      h.textContent!.trim(),
    );

  it('mostra le categorie attive e, a richiesta, anche le disattivate', async () => {
    const fixture = await crea();

    expect(servizio.elenco).toHaveBeenCalledWith({ includiInattive: true });
    expect(nomi(fixture)).toEqual(['Servizi']);

    fixture.componentInstance.mostraDisattivati.set(true);
    fixture.detectChanges();

    expect(nomi(fixture)).toEqual(['Servizi', 'Spesa energetica']);
    expect(fixture.nativeElement.querySelectorAll('.categoria-utenza')[1].textContent).toContain('Disattivata');
  });

  it("offline: mostra l'ultimo elenco e non permette di creare o modificare", async () => {
    online.set(false);
    onLine.mockReturnValue(false);
    const fixture = await crea();

    expect(nomi(fixture)).toEqual(['Servizi']);
    expect(fixture.nativeElement.querySelector('ion-fab-button').disabled).toBe(true);

    await fixture.componentInstance.apri(fixture.componentInstance.categorie()![0]);

    expect(modali.create).not.toHaveBeenCalled();
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ message: 'Serve la connessione' }));
  });

  it('riattiva una categoria disattivata', async () => {
    servizio.modifica.mockResolvedValue(categoria(2, 'Spesa energetica'));
    const fixture = await crea();
    const sliding = { close: vi.fn().mockResolvedValue(undefined) };

    await fixture.componentInstance.riattiva(fixture.componentInstance.categorie()![1], sliding as never);

    expect(servizio.modifica).toHaveBeenCalledWith(2, { nome: 'Spesa energetica', attiva: true });
  });
});
