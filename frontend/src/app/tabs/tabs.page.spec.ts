import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { NotificheService } from '../core/notifiche.service';
import { SincronizzazioneService } from '../core/offline/sincronizzazione.service';

import { TabsPage } from './tabs.page';

describe('TabsPage', () => {
  let component: TabsPage;
  let fixture: ComponentFixture<TabsPage>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TabsPage],
      providers: [
        provideRouter([]),
        { provide: AbitazioneCorrenteService, useValue: { inizializza: () => Promise.resolve() } },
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

  it('ha le schede Spesa e Dare/Avere tra Bollette e Dashboard', () => {
    const schede = [...(fixture.nativeElement as HTMLElement).querySelectorAll('ion-tab-button ion-label')];

    expect(schede.map((s) => s.textContent?.trim())).toEqual([
      'Movimenti',
      'Bollette',
      'Spesa',
      'Dare/Avere',
      'Dashboard',
      'Impostazioni',
    ]);
  });
});
