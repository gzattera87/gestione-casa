import { signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Fornitore } from '../core/modelli';
import { ConnettivitaService } from '../core/offline/connettivita.service';

import { FornitoriPage } from './fornitori.page';
import { FornitoriService } from './fornitori.service';

const fornitore = (id: number, nome: string, attiva = true): Fornitore => ({ id, nome, note: null, attiva });

describe('FornitoriPage', () => {
  const servizio = { elenco: vi.fn(), elimina: vi.fn(), modifica: vi.fn() };
  const modali = { create: vi.fn() };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const online = signal(true);
  let onLine: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    vi.clearAllMocks();
    online.set(true);
    onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    servizio.elenco.mockResolvedValue([
      fornitore(1, 'Esselunga'),
      fornitore(2, 'Lidl'),
      fornitore(3, 'Supermercato Esse', false),
    ]);

    await TestBed.configureTestingModule({
      imports: [FornitoriPage],
      providers: [
        provideRouter([]),
        { provide: FornitoriService, useValue: servizio },
        { provide: AbitazioneCorrenteService, useValue: { abitazioneId: signal<number | null>(7) } },
        { provide: ConnettivitaService, useValue: { online } },
        { provide: ModalController, useValue: modali },
        { provide: ToastController, useValue: toast },
      ],
    }).compileComponents();
  });

  afterEach(() => onLine.mockRestore());

  async function stabilizza(fixture: ComponentFixture<FornitoriPage>): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((fine) => setTimeout(fine));
    fixture.detectChanges();
  }

  const nomi = (fixture: ComponentFixture<FornitoriPage>): string[] =>
    Array.from(fixture.nativeElement.querySelectorAll('.fornitore h2') as NodeListOf<HTMLElement>).map((h) =>
      h.textContent!.trim(),
    );

  it('mostra i fornitori attivi e, a richiesta, anche i disattivati', async () => {
    const fixture = TestBed.createComponent(FornitoriPage);
    await stabilizza(fixture);

    expect(servizio.elenco).toHaveBeenCalledWith({ includiInattive: true });
    expect(nomi(fixture)).toEqual(['Esselunga', 'Lidl']);

    fixture.componentInstance.mostraDisattivati.set(true);
    fixture.detectChanges();

    expect(nomi(fixture)).toEqual(['Esselunga', 'Lidl', 'Supermercato Esse']);
    expect(fixture.nativeElement.querySelectorAll('.fornitore')[2].classList).toContain('inattiva');
  });

  it('Ricerca: "esse" mostra solo i nomi che lo contengono, senza distinzione maiuscole/minuscole', async () => {
    const fixture = TestBed.createComponent(FornitoriPage);
    await stabilizza(fixture);
    fixture.componentInstance.mostraDisattivati.set(true);

    fixture.componentInstance.cerca('esse');
    fixture.detectChanges();

    expect(nomi(fixture)).toEqual(['Esselunga', 'Supermercato Esse']);

    fixture.componentInstance.cerca('coop');
    fixture.detectChanges();

    expect(nomi(fixture)).toEqual([]);
    expect(fixture.nativeElement.querySelector('.vuoto')?.textContent).toContain('Nessun fornitore corrisponde');
  });

  it("Fornitori offline: mostra l'ultimo elenco e non permette di creare o modificare", async () => {
    online.set(false);
    onLine.mockReturnValue(false);
    const fixture = TestBed.createComponent(FornitoriPage);
    await stabilizza(fixture);

    expect(nomi(fixture)).toEqual(['Esselunga', 'Lidl']);
    expect(fixture.nativeElement.querySelector('ion-fab-button').disabled).toBe(true);
    expect(fixture.nativeElement.querySelector('ion-item-sliding').disabled).toBe(true);
    expect(fixture.nativeElement.querySelector('.suggerimento').textContent).toContain('serve la connessione');

    await fixture.componentInstance.apri(fixture.componentInstance.fornitori()![0]);

    expect(modali.create).not.toHaveBeenCalled();
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ message: 'Serve la connessione' }));
  });

  it('eliminando un fornitore usato avvisa che è stato disattivato', async () => {
    servizio.elimina.mockResolvedValue(fornitore(1, 'Esselunga', false));
    const fixture = TestBed.createComponent(FornitoriPage);
    await stabilizza(fixture);
    const sliding = { close: vi.fn().mockResolvedValue(undefined) };

    await fixture.componentInstance.elimina(fixture.componentInstance.fornitori()![0], sliding as never);

    expect(servizio.elimina).toHaveBeenCalledWith(1);
    expect(toast.create).toHaveBeenCalledWith(
      expect.objectContaining({ message: '"Esselunga" è usato: è stato disattivato e non sarà più proposto.' }),
    );
  });

  it('riattiva un fornitore disattivato', async () => {
    servizio.modifica.mockResolvedValue(fornitore(3, 'Supermercato Esse'));
    const fixture = TestBed.createComponent(FornitoriPage);
    await stabilizza(fixture);
    const sliding = { close: vi.fn().mockResolvedValue(undefined) };

    await fixture.componentInstance.riattiva(fixture.componentInstance.fornitori()![2], sliding as never);

    expect(servizio.modifica).toHaveBeenCalledWith(3, { nome: 'Supermercato Esse', note: null, attiva: true });
  });
});
