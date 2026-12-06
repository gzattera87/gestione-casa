import { Component, inject } from '@angular/core';
import { IonSelect, IonSelectOption, IonSkeletonText, IonText } from '@ionic/angular';

import { AbitazioneCorrenteService } from '../../core/abitazione-corrente.service';

/**
 * Abitazione corrente nell'intestazione: con una sola abitazione ne mostra il nome,
 * con più abitazioni permette di cambiarla.
 */
@Component({
  selector: 'app-selettore-abitazione',
  template: `
    @if (abitazioni().length > 1) {
      <ion-select
        interface="popover"
        aria-label="Abitazione corrente"
        [value]="abitazioneId()"
        (ionChange)="cambia($event.detail.value)"
      >
        @for (a of abitazioni(); track a.id) {
          <ion-select-option [value]="a.id">{{ a.nome }}</ion-select-option>
        }
      </ion-select>
    } @else if (abitazione(); as a) {
      <ion-text class="nome">{{ a.nome }}</ion-text>
    } @else {
      <ion-skeleton-text [animated]="true" class="segnaposto"></ion-skeleton-text>
    }
  `,
  styles: `
    :host {
      display: flex;
      align-items: center;
      padding-inline: 8px;
    }
    .nome {
      font-size: 0.95rem;
      color: var(--ion-color-medium);
    }
    .segnaposto {
      width: 6rem;
      height: 1rem;
    }
  `,
  imports: [IonSelect, IonSelectOption, IonText, IonSkeletonText],
})
export class SelettoreAbitazioneComponent {
  private readonly servizio = inject(AbitazioneCorrenteService);

  readonly abitazioni = this.servizio.abitazioni;
  readonly abitazione = this.servizio.abitazione;
  readonly abitazioneId = this.servizio.abitazioneId;

  cambia(id: number): void {
    void this.servizio.seleziona(id);
  }
}
