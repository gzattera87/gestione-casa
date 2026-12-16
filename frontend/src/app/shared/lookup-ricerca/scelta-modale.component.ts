import { Component, computed, inject, input, signal, viewChild } from '@angular/core';
import {
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonItem,
  IonLabel,
  IonList,
  IonNote,
  IonRadio,
  IonRadioGroup,
  IonSearchbar,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { NUOVO } from '../lookup-nuovo/lookup-nuovo.directive';
import { contieneTesto } from '../testo';

export interface VoceScelta {
  valore: unknown;
  testo: string;
  disabilitata: boolean;
}

/**
 * Elenco di scelta con casella di ricerca. Chiude con ruolo 'scelta' e il valore della voce toccata.
 * La voce «+ Nuovo…» (valore `NUOVO`) non è filtrata e sta sempre in fondo.
 */
@Component({
  selector: 'app-scelta-modale',
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-button class="annulla" (click)="annulla()">Annulla</ion-button>
        </ion-buttons>
        <ion-title>{{ titolo() }}</ion-title>
      </ion-toolbar>
      <ion-toolbar>
        <ion-searchbar
          placeholder="Cerca"
          aria-label="Cerca"
          [debounce]="0"
          (ionInput)="cercato.set($event.detail.value ?? '')"
        ></ion-searchbar>
      </ion-toolbar>
    </ion-header>
    <ion-content>
      <ion-list>
        <ion-radio-group [value]="valore()">
          @for (v of trovate(); track v.valore) {
            <ion-item>
              <ion-radio
                [value]="v.valore"
                [disabled]="v.disabilitata"
                (click)="scegli(v)"
                (keyup.space)="scegli(v)"
                (keyup.enter)="scegli(v)"
                >{{ v.testo }}</ion-radio
              >
            </ion-item>
          }
        </ion-radio-group>
        @if (trovate().length === 0) {
          <ion-item lines="none">
            <ion-note class="nessun-risultato">Nessuna voce corrisponde alla ricerca</ion-note>
          </ion-item>
        }
        @if (nuova(); as n) {
          <ion-item class="nuova" [button]="true" [detail]="false" (click)="scegli(n)">
            <ion-label color="primary">{{ n.testo }}</ion-label>
          </ion-item>
        }
      </ion-list>
    </ion-content>
  `,
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonSearchbar,
    IonContent,
    IonList,
    IonRadioGroup,
    IonRadio,
    IonItem,
    IonLabel,
    IonNote,
  ],
})
export class SceltaModaleComponent {
  private readonly modale = inject(ModalController);
  private readonly ricerca = viewChild.required(IonSearchbar);

  readonly titolo = input('');
  readonly voci = input<VoceScelta[]>([]);
  readonly valore = input<unknown>(null);

  readonly cercato = signal('');
  readonly trovate = computed(() =>
    this.voci().filter((v) => v.valore !== NUOVO && contieneTesto(v.testo, this.cercato())),
  );
  readonly nuova = computed(() => this.voci().find((v) => v.valore === NUOVO));

  /** Con il mouse si può scrivere subito; sul touch la tastiera a schermo coprirebbe l'elenco. */
  ionViewDidEnter(): void {
    if (window.matchMedia?.('(pointer: fine)').matches) {
      void this.ricerca().setFocus();
    }
  }

  scegli(voce: VoceScelta): void {
    if (!voce.disabilitata) {
      void this.modale.dismiss(voce.valore, 'scelta');
    }
  }

  annulla(): void {
    void this.modale.dismiss(null, 'annulla');
  }
}
