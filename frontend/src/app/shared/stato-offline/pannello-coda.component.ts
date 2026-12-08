import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, Injector, inject } from '@angular/core';
import {
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonItem,
  IonLabel,
  IonList,
  IonNote,
  IonSpinner,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { CodaMovimentiService } from '../../core/offline/coda-movimenti.service';
import { ConnettivitaService } from '../../core/offline/connettivita.service';
import { SincronizzazioneService } from '../../core/offline/sincronizzazione.service';
import { StatoSincronizzazioneService } from '../../core/offline/stato-sincronizzazione.service';

/** Movimenti salvati sul dispositivo e non ancora inviati, di tutte le abitazioni, con "Sincronizza ora". */
@Component({
  selector: 'app-pannello-coda',
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-title>Da sincronizzare</ion-title>
        <ion-buttons slot="end">
          <ion-button (click)="chiudi()">Chiudi</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>
    <ion-content>
      @if (operazioni().length === 0) {
        <p class="ion-padding"><ion-text color="medium">Tutti i movimenti sono sincronizzati.</ion-text></p>
      } @else {
        <ion-list>
          @for (op of operazioni(); track op.chiaveClient) {
            <ion-item class="operazione">
              <ion-label>
                <h2>{{ op.richiesta.descrizione || op.anteprima.categoriaNome || 'Giroconto' }}</h2>
                <p>{{ op.richiesta.data | date: 'd MMM yyyy' }} · {{ op.anteprima.abitazioneNome }}</p>
                @if (op.stato === 'DaCorreggere') {
                  <p>
                    <ion-text color="danger">Da correggere: {{ op.errore?.messaggio }}</ion-text>
                  </p>
                } @else if (op.stato === 'InInvio') {
                  <p>In invio…</p>
                } @else {
                  <p>In attesa{{ op.tentativi > 0 ? ' · nuovo tentativo a breve' : '' }}</p>
                }
              </ion-label>
              <ion-note slot="end">{{ op.richiesta.importo | currency: 'EUR' }}</ion-note>
            </ion-item>
          }
        </ion-list>
        <div class="ion-padding">
          <ion-button expand="block" [disabled]="!online() || inCorso()" (click)="sincronizzaOra()">
            @if (inCorso()) {
              <ion-spinner name="crescent" slot="start"></ion-spinner>
            }
            Sincronizza ora
          </ion-button>
          @if (!online()) {
            <ion-note class="ion-text-center" style="display: block">Serve la connessione</ion-note>
          }
        </div>
      }
    </ion-content>
  `,
  imports: [
    CurrencyPipe,
    DatePipe,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonContent,
    IonList,
    IonItem,
    IonLabel,
    IonNote,
    IonText,
    IonSpinner,
  ],
})
export class PannelloCodaComponent {
  private readonly modale = inject(ModalController);
  private readonly injector = inject(Injector);

  readonly operazioni = inject(CodaMovimentiService).operazioni;
  readonly online = inject(ConnettivitaService).online;
  readonly inCorso = inject(StatoSincronizzazioneService).inCorso;

  sincronizzaOra(): Promise<void> {
    return this.injector.get(SincronizzazioneService).sincronizza();
  }

  chiudi(): Promise<boolean> {
    return this.modale.dismiss();
  }
}
