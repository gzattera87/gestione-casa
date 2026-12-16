import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { ModalController } from '@ionic/angular';
import { vi } from 'vitest';

import { NUOVO } from '../lookup-nuovo/lookup-nuovo.directive';

import { SceltaModaleComponent, type VoceScelta } from './scelta-modale.component';

const voce = (valore: unknown, testo: string): VoceScelta => ({ valore, testo, disabilitata: false });
const VOCI = [voce(null, 'Nessuno'), voce(1, 'Enel'), voce(2, 'Esselunga'), voce(NUOVO, '+ Nuovo…')];

describe('SceltaModaleComponent', () => {
  const modale = { dismiss: vi.fn().mockResolvedValue(true) };
  let fixture: ComponentFixture<SceltaModaleComponent>;
  let el: HTMLElement;

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      imports: [SceltaModaleComponent],
      providers: [{ provide: ModalController, useValue: modale }],
    });
    fixture = TestBed.createComponent(SceltaModaleComponent);
    fixture.componentRef.setInput('titolo', 'Fornitore');
    fixture.componentRef.setInput('voci', VOCI);
    fixture.componentRef.setInput('valore', 1);
    fixture.detectChanges();
    el = fixture.nativeElement as HTMLElement;
  });

  afterEach(() => vi.unstubAllGlobals());

  function cerca(testo: string): void {
    el.querySelector('ion-searchbar')!.dispatchEvent(new CustomEvent('ionInput', { detail: { value: testo } }));
    fixture.detectChanges();
  }

  const radio = () => [...el.querySelectorAll('ion-radio')];
  const testi = () => radio().map((r) => r.textContent?.trim());

  it('mostra titolo e voci, con «+ Nuovo…» in fondo', () => {
    expect(el.querySelector('ion-title')?.textContent).toContain('Fornitore');
    expect(testi()).toEqual(['Nessuno', 'Enel', 'Esselunga']);
    expect(el.querySelector('ion-list')?.lastElementChild?.textContent).toContain('+ Nuovo…');
  });

  it('indica la voce corrente', () => {
    expect((el.querySelector('ion-radio-group') as HTMLIonRadioGroupElement).value).toBe(1);
  });

  it('filtra mentre si scrive e ripristina tutto a ricerca svuotata', () => {
    cerca('sel');
    expect(testi()).toEqual(['Esselunga']);
    cerca('');
    expect(testi()).toEqual(['Nessuno', 'Enel', 'Esselunga']);
  });

  it('senza risultati lo dice e tiene «+ Nuovo…»', () => {
    cerca('idraulico');
    expect(testi()).toEqual([]);
    expect(el.querySelector('.nessun-risultato')?.textContent).toContain('Nessuna voce corrisponde alla ricerca');
    expect(el.querySelector('ion-item.nuova')).not.toBeNull();
  });

  it('il tocco chiude con la voce, anche se già scelta', () => {
    radio()[1].dispatchEvent(new MouseEvent('click'));
    expect(modale.dismiss).toHaveBeenCalledWith(1, 'scelta');
  });

  it('si sceglie anche da tastiera', () => {
    radio()[2].dispatchEvent(new KeyboardEvent('keyup', { key: ' ' }));
    expect(modale.dismiss).toHaveBeenCalledWith(2, 'scelta');
  });

  it('Annulla chiude senza scelta', () => {
    el.querySelector<HTMLElement>('ion-button.annulla')!.click();
    expect(modale.dismiss).toHaveBeenCalledWith(null, 'annulla');
  });

  it.each([true, false])('porta il fuoco sulla ricerca solo con puntatore preciso (%s)', (preciso) => {
    vi.stubGlobal('matchMedia', vi.fn().mockReturnValue({ matches: preciso }));
    const setFocus = vi.fn().mockResolvedValue(undefined);
    Object.assign(el.querySelector('ion-searchbar')!, { setFocus });

    fixture.componentInstance.ionViewDidEnter();

    expect(setFocus).toHaveBeenCalledTimes(preciso ? 1 : 0);
  });
});
