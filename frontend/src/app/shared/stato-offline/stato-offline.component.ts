import { Component, Injector, inject } from '@angular/core';
import { IonChip, IonIcon, IonLabel, IonSpinner, ModalController } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { cloudOfflineOutline, cloudUploadOutline } from 'ionicons/icons';

import { CodaMovimentiService } from '../../core/offline/coda-movimenti.service';
import { ConnettivitaService } from '../../core/offline/connettivita.service';
import { StatoSincronizzazioneService } from '../../core/offline/stato-sincronizzazione.service';

import { PannelloCodaComponent } from './pannello-coda.component';

/**
 * Indicatori nell'intestazione: "Offline" senza connessione e "N da sincronizzare" (con spinner
 * durante l'invio) se ci sono movimenti in coda; quest'ultimo apre il pannello della coda.
 */
@Component({
  selector: 'app-stato-offline',
  template: `
    @if (!online()) {
      <ion-chip class="offline" color="medium" role="status">
        <ion-icon name="cloud-offline-outline" aria-hidden="true"></ion-icon>
        <ion-label>Offline</ion-label>
      </ion-chip>
    }
    @if (numero() > 0) {
      <ion-chip class="da-sincronizzare" color="warning" (click)="apriPannello()">
        @if (inCorso()) {
          <ion-spinner name="crescent" aria-hidden="true"></ion-spinner>
        } @else {
          <ion-icon name="cloud-upload-outline" aria-hidden="true"></ion-icon>
        }
        <ion-label>{{ numero() }} da sincronizzare</ion-label>
      </ion-chip>
    }
  `,
  styles: `
    :host {
      display: flex;
      align-items: center;
    }
    ion-chip {
      margin: 0 2px;
      height: 28px;
      font-size: 0.8rem;
    }
    ion-spinner {
      width: 16px;
      height: 16px;
      margin-inline-end: 4px;
    }
  `,
  imports: [IonChip, IonIcon, IonLabel, IonSpinner],
})
export class StatoOfflineComponent {
  // ModalController solo al tocco: l'indicatore non aggiunge dipendenze alle pagine.
  private readonly injector = inject(Injector);

  readonly online = inject(ConnettivitaService).online;
  readonly numero = inject(CodaMovimentiService).numero;
  readonly inCorso = inject(StatoSincronizzazioneService).inCorso;

  constructor() {
    addIcons({ cloudOfflineOutline, cloudUploadOutline });
  }

  async apriPannello(): Promise<void> {
    const modale = await this.injector.get(ModalController).create({ component: PannelloCodaComponent });
    await modale.present();
  }
}
