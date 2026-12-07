import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonSkeletonText,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { flash, home, logOut, personCircle, pricetags, wallet } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AuthService } from '../core/auth.service';
import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';

@Component({
  selector: 'app-impostazioni',
  templateUrl: 'impostazioni.page.html',
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonIcon,
    IonLabel,
    IonSkeletonText,
    RouterLink,
    SelettoreAbitazioneComponent,
  ],
})
export class ImpostazioniPage {
  private readonly auth = inject(AuthService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly router = inject(Router);

  readonly me = this.abitazioneCorrente.me;
  readonly abitazione = this.abitazioneCorrente.abitazione;

  constructor() {
    addIcons({ personCircle, home, logOut, pricetags, wallet, flash });
  }

  async esci(): Promise<void> {
    await this.auth.esci();
    await this.abitazioneCorrente.reimposta();
    await this.router.navigateByUrl('/login', { replaceUrl: true });
  }
}
