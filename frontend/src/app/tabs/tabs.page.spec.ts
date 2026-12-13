import { Component } from '@angular/core';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Platform } from '@ionic/angular';
import type { Subscription } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { NotificheService } from '../core/notifiche.service';
import { SincronizzazioneService } from '../core/offline/sincronizzazione.service';

import { TabsPage } from './tabs.page';

@Component({ template: '' })
class PaginaFintaComponent {}

describe('TabsPage', () => {
  let component: TabsPage;
  let fixture: ComponentFixture<TabsPage>;

  const elemento = () => fixture.nativeElement as HTMLElement;
  const miaArea = () => elemento().querySelector<HTMLButtonElement>('button.mia-area')!;
  const vociMenu = () => elemento().querySelectorAll('[role="menuitem"]');

  async function aggiorna(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  async function vaiA(url: string): Promise<void> {
    await TestBed.inject(Router).navigateByUrl(url);
    await aggiorna();
  }

  async function toccaMiaArea(): Promise<void> {
    miaArea().click();
    await aggiorna();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TabsPage],
      providers: [
        provideRouter([{ path: '**', component: PaginaFintaComponent }]),
        {
          provide: AbitazioneCorrenteService,
          useValue: { inizializza: () => Promise.resolve(), abitazioni: () => [{}] },
        },
        { provide: SincronizzazioneService, useValue: { avvia: () => Promise.resolve() } },
        { provide: NotificheService, useValue: { inizializza: () => Promise.resolve() } },
      ],
    }).compileComponents();
  });

  beforeEach(() => {
    fixture = TestBed.createComponent(TabsPage);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('ha quattro voci: Movimenti, Spesa, Dare/Avere e La mia area', () => {
    const voci = [...elemento().querySelectorAll('ion-tab-bar ion-label')];

    expect(voci.map((v) => v.textContent?.trim())).toEqual(['Movimenti', 'Spesa', 'Dare/Avere', 'La mia area']);
  });

  it('apre il menu e lo richiude al secondo tocco', async () => {
    expect(miaArea().getAttribute('aria-expanded')).toBe('false');

    await toccaMiaArea();
    expect(vociMenu().length).toBe(3);
    expect(miaArea().getAttribute('aria-expanded')).toBe('true');

    await toccaMiaArea();
    expect(vociMenu().length).toBe(0);
  });

  it('chiude il menu quando cambia pagina', async () => {
    await toccaMiaArea();

    await vaiA('/tabs/spesa');

    expect(component.menuAperto()).toBe(false);
  });

  it('chiude il menu col tasto Indietro, ascoltato solo a menu aperto', async () => {
    const annulla = vi.fn();
    let indietro: (() => void) | undefined;
    const registra = vi
      .spyOn(TestBed.inject(Platform).backButton, 'subscribeWithPriority')
      .mockImplementation((_priorita, gestore) => {
        indietro = () => void gestore(() => undefined);
        return { unsubscribe: annulla } as unknown as Subscription;
      });
    expect(registra).not.toHaveBeenCalled();

    await toccaMiaArea();
    expect(registra).toHaveBeenCalledWith(101, expect.any(Function));

    indietro!();
    await aggiorna();

    expect(component.menuAperto()).toBe(false);
    expect(annulla).toHaveBeenCalled();
  });

  it.each([
    ['/tabs/impostazioni/categorie', true],
    ['/tabs/bollette?abitazione=7', true],
    ['/tabs/dashboard/conti', true],
    ['/tabs/spesa/3', false],
    ['/tabs/movimenti', false],
  ])('su %s evidenzia "La mia area": %s', async (url, evidenziata) => {
    await vaiA(url);

    expect(miaArea().classList.contains('tab-selected')).toBe(evidenziata);
    expect(miaArea().getAttribute('aria-current')).toBe(evidenziata ? 'page' : null);
  });
});
