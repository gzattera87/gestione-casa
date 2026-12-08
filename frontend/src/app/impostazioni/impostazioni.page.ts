import { Component, inject, signal } from '@angular/core';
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
  IonToggle,
  IonToolbar,
  type ToggleCustomEvent,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { fingerPrint, flash, home, logOut, personCircle, pricetags, repeat, wallet } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { AuthService } from '../core/auth.service';
import { SbloccoBiometricoService } from '../core/sblocco-biometrico.service';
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
    IonToggle,
    RouterLink,
    SelettoreAbitazioneComponent,
  ],
})
export class ImpostazioniPage {
  private readonly auth = inject(AuthService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly router = inject(Router);
  private readonly sblocco = inject(SbloccoBiometricoService);
  private readonly toast = inject(ToastController);

  readonly me = this.abitazioneCorrente.me;
  readonly abitazione = this.abitazioneCorrente.abitazione;
  readonly biometriaDisponibile = this.sblocco.disponibile;
  readonly sbloccoAttivo = this.sblocco.attivo;
  readonly inCorso = signal(false);

  constructor() {
    addIcons({ personCircle, home, logOut, pricetags, wallet, flash, fingerPrint, repeat });
    void this.sblocco.inizializza();
  }

  async cambiaSblocco(evento: ToggleCustomEvent): Promise<void> {
    const toggle = evento.target;
    this.inCorso.set(true);
    try {
      if (!evento.detail.checked) {
        await this.sblocco.disattiva();
        return;
      }
      if (await this.sblocco.attiva()) {
        await this.mostra('Sblocco con impronta / Face ID attivato.', 'success');
      } else {
        // Verifica annullata o fallita: l'opzione resta disattivata.
        toggle.checked = false;
        await this.mostra('Attivazione non riuscita: verifica biometrica annullata o non disponibile.', 'warning');
      }
    } finally {
      this.inCorso.set(false);
    }
  }

  async esci(): Promise<void> {
    await this.auth.esci();
    await this.abitazioneCorrente.reimposta();
    await this.router.navigateByUrl('/login', { replaceUrl: true });
  }

  private async mostra(messaggio: string, colore: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
