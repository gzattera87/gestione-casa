import { Component, effect, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  AlertController,
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonFab,
  IonFabButton,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonNote,
  IonText,
  IonTitle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, checkmarkCircle, home } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import { serveConnessione } from '../shared/serve-connessione';

import { AbitazioniService } from './abitazioni.service';
import { chiediDatiAbitazione } from './conferma-nome';

/** Impostazioni → Abitazioni: elenco con ruolo, abitazione corrente, "Nuova abitazione". */
@Component({
  selector: 'app-abitazioni',
  templateUrl: 'abitazioni.page.html',
  styleUrls: ['abitazioni.page.scss'],
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonList,
    IonItem,
    IonIcon,
    IonLabel,
    IonNote,
    IonText,
    IonButton,
    IonFab,
    IonFabButton,
    RouterLink,
  ],
})
export class AbitazioniPage {
  private readonly servizio = inject(AbitazioniService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly alerts = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly me = this.abitazioneCorrente.me;
  readonly abitazioni = this.abitazioneCorrente.abitazioni;
  readonly abitazioneId = this.abitazioneCorrente.abitazioneId;
  private readonly propostaFatta = signal(false);

  constructor() {
    addIcons({ add, home, checkmarkCircle });

    // Nessuna abitazione (ultima eliminata o abbandonata): si propone subito di crearne una.
    effect(() => {
      if (this.me() !== null && this.abitazioni().length === 0 && !this.propostaFatta()) {
        this.propostaFatta.set(true);
        void this.nuova();
      }
    });
  }

  async nuova(): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const dati = await chiediDatiAbitazione(this.alerts, { titolo: 'Nuova abitazione', azione: 'Crea' });
    if (!dati) {
      return;
    }
    try {
      const creata = await this.servizio.crea(dati);
      await this.abitazioneCorrente.aggiorna();
      await this.abitazioneCorrente.seleziona(creata.id);
      await this.mostraMessaggio(`"${creata.nome}" creata: ora è l'abitazione corrente.`);
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
