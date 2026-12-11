import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import {
  AlertController,
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSkeletonText,
  IonTitle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { checkmarkCircle, create, exit, gitCompare, people, swapHorizontal, trash, wallet } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { AbitazioneDettaglio } from '../core/modelli';
import { serveConnessione } from '../shared/serve-connessione';

import { AbitazioniService } from './abitazioni.service';
import { chiediDatiAbitazione, confermaConNome } from './conferma-nome';

/**
 * Dettaglio di un'abitazione: nome e indirizzo, membri, "Abbandona" ed "Elimina".
 * Modifica ed eliminazione sono solo per l'Amministratore.
 */
@Component({
  selector: 'app-abitazione',
  templateUrl: 'abitazione.page.html',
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
    IonIcon,
    IonLabel,
    IonNote,
    IonSkeletonText,
    RouterLink,
  ],
})
export class AbitazionePage {
  private readonly servizio = inject(AbitazioniService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly alerts = inject(AlertController);
  private readonly toast = inject(ToastController);
  private readonly router = inject(Router);

  /** Dalla rotta /tabs/impostazioni/abitazioni/:id. */
  readonly id = input.required<string>();
  private readonly abitazioneId = computed(() => Number(this.id()));

  readonly abitazione = signal<AbitazioneDettaglio | null>(null);
  readonly amministratore = computed(() => this.abitazione()?.ruolo === 'Amministratore');
  readonly corrente = computed(() => this.abitazioneCorrente.abitazioneId() === this.abitazioneId());

  constructor() {
    addIcons({ create, people, exit, trash, checkmarkCircle, gitCompare, swapHorizontal, wallet });
    effect(() => void this.carica(this.abitazioneId()));
  }

  async carica(id: number): Promise<void> {
    try {
      this.abitazione.set(await this.servizio.dettaglio(id));
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
      await this.router.navigateByUrl('/tabs/impostazioni/abitazioni', { replaceUrl: true });
    }
  }

  async rendiCorrente(): Promise<void> {
    await this.abitazioneCorrente.seleziona(this.abitazioneId());
    await this.mostraMessaggio(`Ora lavori su "${this.abitazione()?.nome}".`);
  }

  async modifica(): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const a = this.abitazione();
    if (!a) {
      return;
    }
    const dati = await chiediDatiAbitazione(this.alerts, {
      titolo: 'Modifica abitazione',
      azione: 'Salva',
      nome: a.nome,
      indirizzo: a.indirizzo,
    });
    if (!dati) {
      return;
    }
    try {
      this.abitazione.set(await this.servizio.modifica(a.id, dati));
      await this.abitazioneCorrente.aggiorna();
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  async abbandona(): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const a = this.abitazione();
    if (!a) {
      return;
    }

    // L'unico membro che esce elimina l'abitazione: serve la stessa conferma dell'eliminazione.
    const confermato =
      a.numeroMembri === 1
        ? await confermaConNome(this.alerts, {
            nome: a.nome,
            titolo: 'Abbandona ed elimina',
            messaggio: `Sei l'unico membro: uscendo, "${a.nome}" verrà eliminata con tutti i suoi movimenti, bollette e anagrafiche.`,
            azione: 'Elimina',
          })
        : await this.conferma(
            'Abbandona abitazione',
            `Non potrai più vedere i dati di "${a.nome}". I movimenti che hai registrato restano nell'abitazione.`,
            'Abbandona',
          );
    if (!confermato) {
      return;
    }

    try {
      await this.servizio.abbandona(a.id);
      await this.dopoUscita(a.numeroMembri === 1 ? `"${a.nome}" eliminata.` : `Sei uscito da "${a.nome}".`);
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  async elimina(): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const a = this.abitazione();
    if (!a) {
      return;
    }
    const confermato = await confermaConNome(this.alerts, {
      nome: a.nome,
      titolo: 'Elimina abitazione',
      messaggio: `"${a.nome}" verrà eliminata per tutti i membri, con tutti i movimenti, le bollette e le anagrafiche. L'operazione non si può annullare.`,
      azione: 'Elimina',
    });
    if (!confermato) {
      return;
    }

    try {
      await this.servizio.elimina(a.id);
      await this.dopoUscita(`"${a.nome}" eliminata.`);
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  /** Ricarica le abitazioni: se era la corrente se ne seleziona un'altra; se non ne restano, si propone di crearne una. */
  private async dopoUscita(messaggio: string): Promise<void> {
    await this.abitazioneCorrente.aggiorna();
    await this.router.navigateByUrl('/tabs/impostazioni/abitazioni', { replaceUrl: true });
    await this.mostraMessaggio(messaggio);
  }

  private async conferma(titolo: string, messaggio: string, azione: string): Promise<boolean> {
    const alert = await this.alerts.create({
      header: titolo,
      message: messaggio,
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: azione, role: 'destructive', cssClass: 'alert-button-danger' },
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
