import { Component } from '@angular/core';
import { IonButtons, IonContent, IonHeader, IonIcon, IonText, IonTitle, IonToolbar } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { swapVertical } from 'ionicons/icons';

import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';

@Component({
  selector: 'app-movimenti',
  templateUrl: 'movimenti.page.html',
  styleUrls: ['../shared/pagina-vuota.scss'],
  imports: [IonHeader, IonToolbar, IonTitle, IonButtons, IonContent, IonIcon, IonText, SelettoreAbitazioneComponent],
})
export class MovimentiPage {
  constructor() {
    addIcons({ swapVertical });
  }
}
