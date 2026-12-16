import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { IonSelect, IonSelectOption, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Fornitore } from '../../core/modelli';

import { LookupNuovoDirective, NUOVO, conAggiunte } from './lookup-nuovo.directive';

@Component({
  imports: [ReactiveFormsModule, IonSelect, IonSelectOption, LookupNuovoDirective],
  template: `
    <ion-select
      [formControl]="controllo"
      appLookupNuovo="fornitore"
      (creata)="create.update((l) => [...l, $any($event)])"
    >
      <ion-select-option [value]="nuovo">+ Nuovo…</ion-select-option>
    </ion-select>
  `,
})
class OspiteComponent {
  readonly controllo = new FormControl<number | null>(1);
  readonly create = signal<Fornitore[]>([]);
  readonly nuovo = NUOVO;
}

describe('LookupNuovoDirective', () => {
  const modale = { present: vi.fn().mockResolvedValue(undefined), onWillDismiss: vi.fn() };
  const modali = { create: vi.fn().mockResolvedValue(modale) };
  const toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
  const nuovoFornitore: Fornitore = { id: 9, nome: 'Nuovo', note: null, attiva: true };

  function crea(): OspiteComponent {
    TestBed.configureTestingModule({
      providers: [
        { provide: ModalController, useValue: modali },
        { provide: ToastController, useValue: toast },
      ],
    });
    const fixture = TestBed.createComponent(OspiteComponent);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  const attendi = (): Promise<void> => new Promise((r) => setTimeout(r, 200));

  beforeEach(() => {
    vi.clearAllMocks();
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
  });

  it('salvataggio: emette la voce creata e la seleziona', async () => {
    modale.onWillDismiss.mockResolvedValue({ data: nuovoFornitore, role: 'salvato' });
    const c = crea();
    c.controllo.setValue(NUOVO);
    await vi.waitFor(() => expect(c.controllo.value).toBe(9), { timeout: 5000 });
    expect(modali.create).toHaveBeenCalledTimes(1);
    expect(c.create()).toEqual([nuovoFornitore]);
    expect(c.controllo.value).toBe(9);
  });

  it('categoria utenza: apre la sua modale', async () => {
    modale.onWillDismiss.mockResolvedValue({ data: null, role: 'cancel' });
    TestBed.overrideTemplate(
      OspiteComponent,
      `<ion-select [formControl]="controllo" appLookupNuovo="categoria-utenza">
        <ion-select-option [value]="nuovo">+ Nuovo…</ion-select-option>
      </ion-select>`,
    );
    const c = crea();
    c.controllo.setValue(NUOVO);
    await vi.waitFor(() => expect(modali.create).toHaveBeenCalled(), { timeout: 5000 });
    const { component } = modali.create.mock.calls[0][0] as { component: { name: string } };
    expect(component.name).toContain('CategoriaUtenzaModaleComponent');
  });

  it('annullamento: il campo torna al valore precedente e non crea nulla', async () => {
    modale.onWillDismiss.mockResolvedValue({ data: null, role: 'cancel' });
    const c = crea();
    c.controllo.setValue(NUOVO);
    await attendi();
    expect(c.controllo.value).toBe(1);
    expect(c.create()).toEqual([]);
  });

  it('offline: non apre la modale, avvisa e ripristina il valore', async () => {
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    const c = crea();
    c.controllo.setValue(NUOVO);
    await attendi();
    expect(modali.create).not.toHaveBeenCalled();
    expect(toast.create).toHaveBeenCalled();
    expect(c.controllo.value).toBe(1);
  });
});

describe('conAggiunte', () => {
  it('unisce per nome senza duplicati', () => {
    const base = [
      { id: 1, nome: 'B' },
      { id: 2, nome: 'D' },
    ];
    expect(
      conAggiunte(base, [
        { id: 3, nome: 'A' },
        { id: 1, nome: 'B' },
      ]).map((x) => x.id),
    ).toEqual([3, 1, 2]);
  });
});
