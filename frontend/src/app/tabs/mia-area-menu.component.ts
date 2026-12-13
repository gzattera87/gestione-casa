import { Component, type ElementRef, effect, inject, input, output, untracked, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { IonIcon } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { pieChart, receipt, settings } from 'ionicons/icons';

/** Menu a ventaglio "La mia area": le sezioni secondarie, sopra la voce della barra in basso. */
@Component({
  selector: 'app-mia-area-menu',
  templateUrl: 'mia-area-menu.component.html',
  styleUrls: ['mia-area-menu.component.scss'],
  imports: [IonIcon],
  host: { '(document:keydown.escape)': 'annulla()' },
})
export class MiaAreaMenuComponent {
  private readonly router = inject(Router);

  readonly aperto = input(false);
  /** Il pulsante che apre il menu: riprende il focus se si chiude senza scegliere. */
  readonly origine = input<HTMLElement>();
  readonly chiudi = output<void>();

  /** Dall'alto verso il basso. */
  readonly voci = [
    { sezione: 'impostazioni', etichetta: 'Impostazioni', icona: 'settings' },
    { sezione: 'dashboard', etichetta: 'Dashboard', icona: 'pie-chart' },
    { sezione: 'bollette', etichetta: 'Bollette', icona: 'receipt' },
  ];

  private readonly primaVoce = viewChild<ElementRef<HTMLButtonElement>>('voce');
  private eraAperto = false;
  private sceltaFatta = false;

  constructor() {
    addIcons({ receipt, pieChart, settings });

    effect(() => this.primaVoce()?.nativeElement.focus());
    effect(() => {
      const aperto = this.aperto();
      if (this.eraAperto && !aperto && !this.sceltaFatta) {
        untracked(this.origine)?.focus();
      }
      this.eraAperto = aperto;
      this.sceltaFatta = false;
    });
  }

  scegli(sezione: string): void {
    this.sceltaFatta = true;
    void this.router.navigateByUrl(`/tabs/${sezione}`);
    this.chiudi.emit();
  }

  annulla(): void {
    if (this.aperto()) {
      this.chiudi.emit();
    }
  }
}
