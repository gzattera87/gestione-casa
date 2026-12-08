import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import {
  ActionSheetController,
  AlertController,
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonItemOption,
  IonItemOptions,
  IonItemSliding,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { link, personAdd, personCircle, shareSocial, shieldCheckmark, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { AbitazioneDettaglio, Invito, Membro, RuoloAbitazione } from '../core/modelli';
import { serveConnessione } from '../shared/serve-connessione';

import { AbitazioniService } from './abitazioni.service';
import { condividiLink } from './condivisione';

/**
 * Membri di un'abitazione. Tutti vedono nome, email e ruolo; l'Amministratore cambia
 * i ruoli, rimuove i membri, genera e condivide inviti, revoca quelli attivi.
 */
@Component({
  selector: 'app-membri',
  templateUrl: 'membri.page.html',
  styleUrls: ['abitazioni.page.scss'],
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonButton,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonItemSliding,
    IonItemOptions,
    IonItemOption,
    IonIcon,
    IonLabel,
    IonNote,
    IonText,
    IonSkeletonText,
    DatePipe,
  ],
})
export class MembriPage {
  private readonly servizio = inject(AbitazioniService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly azioni = inject(ActionSheetController);
  private readonly alerts = inject(AlertController);
  private readonly toast = inject(ToastController);

  /** Dalla rotta /tabs/impostazioni/abitazioni/:id/membri. */
  readonly id = input.required<string>();
  private readonly abitazioneId = computed(() => Number(this.id()));

  readonly abitazione = signal<AbitazioneDettaglio | null>(null);
  readonly membri = signal<Membro[] | null>(null);
  readonly inviti = signal<Invito[]>([]);
  readonly amministratore = computed(() => this.abitazione()?.ruolo === 'Amministratore');

  constructor() {
    addIcons({ personAdd, personCircle, shieldCheckmark, shareSocial, trash, link });
    effect(() => void this.carica(this.abitazioneId()));
  }

  async carica(id: number = this.abitazioneId()): Promise<void> {
    try {
      const [abitazione, membri] = await Promise.all([this.servizio.dettaglio(id), this.servizio.membri(id)]);
      this.abitazione.set(abitazione);
      this.membri.set(membri);
      this.inviti.set(abitazione.ruolo === 'Amministratore' ? await this.servizio.inviti(id) : []);
    } catch (errore) {
      this.membri.set([]);
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  async gestisci(membro: Membro): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    if (!this.amministratore()) {
      return;
    }
    const nuovoRuolo: RuoloAbitazione = membro.ruolo === 'Amministratore' ? 'Membro' : 'Amministratore';
    const foglio = await this.azioni.create({
      header: membro.nome ?? membro.email,
      buttons: [
        { text: nuovoRuolo === 'Amministratore' ? 'Rendi Amministratore' : 'Rendi Membro', data: 'ruolo' },
        ...(membro.sonoIo ? [] : [{ text: "Rimuovi dall'abitazione", role: 'destructive', data: 'rimuovi' }]),
        { text: 'Annulla', role: 'cancel' },
      ],
    });
    await foglio.present();
    const { data } = await foglio.onDidDismiss<string>();

    try {
      if (data === 'ruolo') {
        await this.servizio.cambiaRuolo(this.abitazioneId(), membro.id, nuovoRuolo);
        if (membro.sonoIo) {
          await this.abitazioneCorrente.aggiorna();
        }
        await this.carica();
      } else if (data === 'rimuovi' && (await this.confermaRimozione(membro))) {
        await this.servizio.rimuovi(this.abitazioneId(), membro.id);
        await this.carica();
        await this.mostraMessaggio(`${membro.nome ?? membro.email} è stato rimosso.`);
      }
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  async invita(): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const foglio = await this.azioni.create({
      header: 'Con quale ruolo?',
      subHeader: 'Il link vale 7 giorni e si può usare una sola volta.',
      buttons: [
        { text: 'Membro: registra movimenti e bollette', data: 'Membro' },
        { text: 'Amministratore: gestisce anche membri e inviti', data: 'Amministratore' },
        { text: 'Annulla', role: 'cancel' },
      ],
    });
    await foglio.present();
    const { data: ruolo } = await foglio.onDidDismiss<RuoloAbitazione>();
    if (!ruolo) {
      return;
    }

    try {
      const invito = await this.servizio.generaInvito(this.abitazioneId(), ruolo);
      this.inviti.update((inviti) => [invito, ...inviti]);
      await this.condividi(invito);
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  async condividi(invito: Invito): Promise<void> {
    const nome = this.abitazione()?.nome ?? 'la mia casa';
    try {
      const esito = await condividiLink(
        `Invito a ${nome}`,
        `Ti invito a condividere "${nome}" sull'app Casa:`,
        invito.link,
      );
      if (esito === 'copiato') {
        await this.mostraMessaggio('Link copiato negli appunti: incollalo in un messaggio.');
      }
    } catch {
      await this.mostraMessaggio(`Copia il link: ${invito.link}`);
    }
  }

  async revoca(invito: Invito, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      await this.servizio.revocaInvito(this.abitazioneId(), invito.id);
      this.inviti.update((inviti) => inviti.filter((i) => i.id !== invito.id));
      await this.mostraMessaggio('Invito revocato: il link non è più utilizzabile.');
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  private async confermaRimozione(membro: Membro): Promise<boolean> {
    const alert = await this.alerts.create({
      header: 'Rimuovi membro',
      message: `${membro.nome ?? membro.email} non potrà più vedere i dati dell'abitazione. I movimenti e le bollette che ha registrato restano.`,
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Rimuovi', role: 'destructive', cssClass: 'alert-button-danger' },
      ],
    });
    await alert.present();
    return (await alert.onDidDismiss()).role === 'destructive';
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
