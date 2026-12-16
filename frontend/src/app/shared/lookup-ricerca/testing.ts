import type { ComponentFixture } from '@angular/core/testing';
import { By } from '@angular/platform-browser';

import { LookupRicercaDirective } from './lookup-ricerca.directive';

/** Nomi dei campi (form control, classe o etichetta) su cui la ricerca è attiva, nell'ordine del template. */
export function campiConRicerca(fixture: ComponentFixture<unknown>): (string | null)[] {
  return fixture.debugElement.queryAll(By.directive(LookupRicercaDirective)).map((d) => {
    const campo = d.nativeElement as HTMLElement;
    return campo.getAttribute('formcontrolname') ?? campo.getAttribute('aria-label') ?? campo.classList.item(0);
  });
}
