import { Component, signal } from '@angular/core';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { IonSelect, IonSelectOption, ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import type { Fornitore } from '../../core/modelli';
import { LookupNuovoDirective, NUOVO } from '../lookup-nuovo/lookup-nuovo.directive';

import { LookupRicercaDirective } from './lookup-ricerca.directive';

@Component({
  imports: [ReactiveFormsModule, IonSelect, IonSelectOption, LookupRicercaDirective, LookupNuovoDirective],
  template: `
    <ion-select
      class="modulo"
      label="Fornitore"
      appLookupRicerca
      appLookupNuovo="fornitore"
      [formControl]="controllo"
      (ionChange)="scelte = scelte + 1"
      (creata)="create.push($any($event))"
    >
      <ion-select-option [value]="null">Nessuno</ion-select-option>
      <ion-select-option [value]="1">Enel</ion-select-option>
      <ion-select-option [value]="2">Esselunga</ion-select-option>
      <ion-select-option [value]="nuovo">+ Nuovo…</ion-select-option>
    </ion-select>
    <ion-select
      class="filtro"
      aria-label="Utenza"
      appLookupRicerca
      [value]="filtro()"
      (ionChange)="filtro.set($event.detail.value)"
    >
      <ion-select-option value="tutte">Tutte</ion-select-option>
      <ion-select-option [value]="5">Luce</ion-select-option>
    </ion-select>
  `,
})
class OspiteComponent {
  readonly controllo = new FormControl<number | null>(1);
  readonly filtro = signal<number | string>('tutte');
  readonly create: Fornitore[] = [];
  readonly nuovo = NUOVO;
  scelte = 0;
}

describe('LookupRicercaDirective', () => {
  let chiudi: (esito: { data?: unknown; role: string }) => void;
  const elenco = {
    present: vi.fn().mockResolvedValue(undefined),
    onDidDismiss: vi.fn(() => new Promise((r) => (chiudi = r))),
  };
  const creazione = { present: vi.fn().mockResolvedValue(undefined), onWillDismiss: vi.fn() };
  const modali = { create: vi.fn() };
  const nuovoFornitore: Fornitore = { id: 9, nome: 'Idraulico Bianchi', note: null, attiva: true };
  let fixture: ComponentFixture<OspiteComponent>;
  let ospite: OspiteComponent;

  beforeEach(() => {
    vi.clearAllMocks();
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(true);
    modali.create.mockImplementation(async ({ component }: { component: { name: string } }) =>
      component.name.includes('SceltaModale') ? elenco : creazione,
    );
    TestBed.configureTestingModule({
      providers: [
        { provide: ModalController, useValue: modali },
        { provide: ToastController, useValue: { create: vi.fn() } },
      ],
    });
    fixture = TestBed.createComponent(OspiteComponent);
    fixture.detectChanges();
    ospite = fixture.componentInstance;
  });

  const campo = (classe: string) =>
    (fixture.nativeElement as HTMLElement).querySelector<HTMLIonSelectElement>(`ion-select.${classe}`)!;
  const attendi = (): Promise<void> => new Promise((r) => setTimeout(r));

  async function apri(classe = 'modulo'): Promise<void> {
    campo(classe).click();
    await vi.waitFor(() => expect(elenco.onDidDismiss).toHaveBeenCalled());
  }

  async function concludi(data: unknown, role = 'scelta'): Promise<void> {
    chiudi({ data, role });
    await attendi();
  }

  it('apre l’elenco con titolo, voci e valore, al posto del menu di Ionic', async () => {
    const nativo = vi.fn();
    campo('modulo').addEventListener('click', nativo);

    await apri();

    expect(nativo).not.toHaveBeenCalled();
    const { componentProps } = modali.create.mock.calls[0][0];
    expect(componentProps.titolo).toBe('Fornitore');
    expect(componentProps.valore).toBe(1);
    expect(componentProps.voci.map((v: { testo: string }) => v.testo)).toEqual([
      'Nessuno',
      'Enel',
      'Esselunga',
      '+ Nuovo…',
    ]);
  });

  it('form control: la scelta imposta il valore e fa scattare ionChange', async () => {
    await apri();
    await concludi(2);

    expect(ospite.controllo.value).toBe(2);
    expect(campo('modulo').value).toBe(2);
    expect(ospite.scelte).toBe(1);
  });

  it('[value] e (ionChange): la scelta aggiorna il filtro, con il titolo da aria-label', async () => {
    await apri('filtro');
    expect(modali.create.mock.calls[0][0].componentProps.titolo).toBe('Utenza');
    await concludi(5);

    expect(ospite.filtro()).toBe(5);
  });

  it.each([
    ['annullamento', undefined, 'backdrop'],
    ['stessa voce', 1, 'scelta'],
  ])('%s: il campo resta com’era', async (_, data, role) => {
    await apri();
    await concludi(data, role);

    expect(ospite.controllo.value).toBe(1);
    expect(ospite.scelte).toBe(0);
  });

  it('campo disabilitato: non si apre nulla', async () => {
    ospite.controllo.disable();
    campo('modulo').click();
    await attendi();

    expect(modali.create).not.toHaveBeenCalled();
  });

  it('doppio click: un solo elenco, riapribile dopo la chiusura', async () => {
    campo('modulo').click();
    campo('modulo').click();
    await vi.waitFor(() => expect(elenco.onDidDismiss).toHaveBeenCalled());
    expect(modali.create).toHaveBeenCalledTimes(1);

    await concludi(undefined, 'annulla');
    campo('modulo').click();
    await attendi();
    expect(modali.create).toHaveBeenCalledTimes(2);
  });

  describe('con «+ Nuovo…»', () => {
    it('apre la creazione a elenco chiuso, poi seleziona la voce salvata', async () => {
      creazione.onWillDismiss.mockResolvedValue({ data: nuovoFornitore, role: 'salvato' });
      await apri();
      expect(modali.create).toHaveBeenCalledTimes(1);

      await concludi(NUOVO);

      await vi.waitFor(() => expect(ospite.controllo.value).toBe(9), { timeout: 5000 });
      expect(modali.create).toHaveBeenCalledTimes(2);
      expect(ospite.create).toEqual([nuovoFornitore]);
    });

    it('annullando la creazione il valore resta quello di prima', async () => {
      creazione.onWillDismiss.mockResolvedValue({ data: null, role: 'cancel' });
      await apri();
      await concludi(NUOVO);

      await vi.waitFor(() => expect(creazione.onWillDismiss).toHaveBeenCalled(), { timeout: 5000 });
      expect(ospite.controllo.value).toBe(1);
      expect(campo('modulo').value).toBe(1);
      expect(ospite.create).toEqual([]);
    });
  });
});
