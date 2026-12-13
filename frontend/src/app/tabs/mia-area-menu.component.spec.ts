import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { MiaAreaMenuComponent } from './mia-area-menu.component';

describe('MiaAreaMenuComponent', () => {
  let fixture: ComponentFixture<MiaAreaMenuComponent>;
  let router: Router;
  let chiusure: number;
  let origine: HTMLButtonElement;

  const elemento = () => fixture.nativeElement as HTMLElement;
  const voci = () => [...elemento().querySelectorAll<HTMLButtonElement>('[role="menuitem"]')];

  async function imposta(aperto: boolean): Promise<void> {
    fixture.componentRef.setInput('aperto', aperto);
    fixture.detectChanges();
    await fixture.whenStable();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MiaAreaMenuComponent], providers: [provideRouter([])] });
    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(MiaAreaMenuComponent);
    chiusure = 0;
    fixture.componentInstance.chiudi.subscribe(() => chiusure++);
    origine = document.body.appendChild(document.createElement('button'));
    fixture.componentRef.setInput('origine', origine);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
  });

  afterEach(() => {
    origine.remove();
    elemento().remove();
  });

  it('chiuso non mostra nulla e ignora Escape', async () => {
    await imposta(false);

    expect(elemento().children.length).toBe(0);
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    expect(chiusure).toBe(0);
  });

  it('mostra Impostazioni, Dashboard e Bollette dall’alto', async () => {
    await imposta(true);

    expect(voci().map((v) => v.textContent?.trim())).toEqual(['Impostazioni', 'Dashboard', 'Bollette']);
  });

  it('la scelta di una voce apre la sezione e chiude il menu', async () => {
    await imposta(true);

    voci()[2].click();

    expect(router.navigateByUrl).toHaveBeenCalledWith('/tabs/bollette');
    expect(chiusure).toBe(1);
  });

  it('chiede la chiusura al tocco sullo sfondo e con Escape', async () => {
    await imposta(true);

    elemento().querySelector<HTMLButtonElement>('.sfondo')!.click();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));

    expect(chiusure).toBe(2);
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it('dà il focus alla prima voce e lo restituisce se si chiude senza scelta', async () => {
    origine.focus();
    await imposta(true);
    expect(document.activeElement).toBe(voci()[0]);

    await imposta(false);
    expect(document.activeElement).toBe(origine);
  });

  it('dopo una scelta non riporta il focus sul pulsante di origine', async () => {
    await imposta(true);

    voci()[1].click();
    await imposta(false);

    expect(document.activeElement).not.toBe(origine);
  });
});
