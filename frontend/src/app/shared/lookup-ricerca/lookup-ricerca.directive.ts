import type { OnDestroy } from '@angular/core';
import { Directive, ElementRef, inject } from '@angular/core';
import { ModalController } from '@ionic/angular';

import { SceltaModaleComponent, type VoceScelta } from './scelta-modale.component';

/**
 * Su un `ion-select` sostituisce il menu di Ionic con un elenco con ricerca. Le voci sono le
 * `ion-select-option` presenti all'apertura; la scelta arriva al modulo con `ionChange`, come
 * quella del menu di Ionic.
 */
@Directive({ selector: 'ion-select[appLookupRicerca]' })
export class LookupRicercaDirective implements OnDestroy {
  private readonly modali = inject(ModalController);
  private readonly elemento = inject<ElementRef<HTMLIonSelectElement>>(ElementRef).nativeElement;
  /** Letta subito: Ionic poi sposta l'attributo dall'host al pulsante interno. */
  private readonly ariaLabel = this.elemento.getAttribute('aria-label');
  private aperto = false;

  /** In cattura, per fermare il click prima che `ion-select` apra il proprio menu. */
  private readonly alClick = (evento: Event): void => {
    if (this.elemento.disabled) {
      return;
    }
    evento.stopImmediatePropagation();
    void this.apri();
  };

  constructor() {
    this.elemento.addEventListener('click', this.alClick, { capture: true });
  }

  ngOnDestroy(): void {
    this.elemento.removeEventListener('click', this.alClick, { capture: true });
  }

  private async apri(): Promise<void> {
    if (this.aperto) {
      return;
    }
    this.aperto = true;
    try {
      const voci: VoceScelta[] = Array.from(this.elemento.querySelectorAll('ion-select-option'), (o) => ({
        valore: o.value,
        testo: o.textContent?.trim() ?? '',
        disabilitata: !!o.disabled,
      }));
      const modale = await this.modali.create({
        component: SceltaModaleComponent,
        componentProps: {
          titolo: this.elemento.label || this.ariaLabel || '',
          voci,
          valore: this.elemento.value,
        },
      });
      await modale.present();
      // Si aspetta la chiusura: un eventuale «+ Nuovo…» apre la creazione sopra il modulo, non sopra l'elenco.
      const { data, role } = await modale.onDidDismiss<unknown>();
      if (role === 'scelta' && data !== this.elemento.value) {
        this.elemento.value = data;
        this.elemento.dispatchEvent(new CustomEvent('ionChange', { detail: { value: data }, bubbles: true }));
      }
    } finally {
      this.aperto = false;
    }
  }
}
