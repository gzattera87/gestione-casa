import { DatePipe } from '@angular/common';
import { Component, effect, inject, signal, untracked } from '@angular/core';
import {
  IonButton,
  IonIcon,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSelect,
  IonSelectOption,
  IonSkeletonText,
  IonToggle,
  type SelectCustomEvent,
  type ToggleCustomEvent,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { notifications, notificationsOff, phonePortrait, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { DispositivoNotifiche, PreferenzeNotifiche } from '../core/modelli';
import { NotificheService } from '../core/notifiche.service';

/**
 * Sezione "Notifiche" delle Impostazioni: stato del dispositivo, attivazione/disattivazione,
 * notifica di prova, dispositivi dell'utente e promemoria delle bollette dell'abitazione corrente.
 */
@Component({
  selector: 'app-notifiche-impostazioni',
  templateUrl: 'notifiche-impostazioni.component.html',
  imports: [
    DatePipe,
    IonList,
    IonListHeader,
    IonItem,
    IonIcon,
    IonLabel,
    IonNote,
    IonButton,
    IonToggle,
    IonSelect,
    IonSelectOption,
    IonSkeletonText,
  ],
})
export class NotificheImpostazioniComponent {
  private readonly notifiche = inject(NotificheService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly toast = inject(ToastController);

  readonly stato = this.notifiche.stato;
  readonly abitazione = this.abitazioneCorrente.abitazione;
  readonly dispositivi = signal<DispositivoNotifiche[] | null>(null);
  readonly preferenze = signal<PreferenzeNotifiche | null>(null);
  readonly inCorso = signal(false);
  readonly giorniPreavviso = [1, 3, 7] as const;

  constructor() {
    addIcons({ notifications, notificationsOff, phonePortrait, trash });
    void this.notifiche.inizializza();
    void this.caricaDispositivi();
    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        untracked(() => void this.caricaPreferenze());
      }
    });
  }

  async attiva(): Promise<void> {
    this.inCorso.set(true);
    try {
      const esito = await this.notifiche.attiva();
      if (esito === 'attive') {
        await this.mostra('Notifiche attive su questo dispositivo.', 'success');
        await this.caricaDispositivi();
      } else if (esito === 'errore') {
        await this.mostra('Attivazione non riuscita. Controlla la connessione e riprova.', 'warning');
      }
    } finally {
      this.inCorso.set(false);
    }
  }

  async disattiva(): Promise<void> {
    this.inCorso.set(true);
    try {
      await this.notifiche.disattiva();
      await this.caricaDispositivi();
    } finally {
      this.inCorso.set(false);
    }
  }

  async prova(): Promise<void> {
    try {
      const esito = await this.notifiche.inviaProva();
      await (esito.inviati > 0
        ? this.mostra(
            esito.inviati === 1
              ? 'Notifica di prova inviata.'
              : `Notifica di prova inviata a ${esito.inviati} dispositivi.`,
            'success',
          )
        : this.mostra('Nessun dispositivo ha ricevuto la notifica di prova.', 'warning'));
    } catch (errore) {
      await this.mostra(messaggioErrore(errore), 'danger');
    }
  }

  async elimina(dispositivo: DispositivoNotifiche): Promise<void> {
    try {
      await this.notifiche.eliminaDispositivo(dispositivo.id);
      this.dispositivi.update((elenco) => elenco?.filter((d) => d.id !== dispositivo.id) ?? null);
    } catch (errore) {
      await this.mostra(messaggioErrore(errore), 'danger');
    }
  }

  async cambiaPromemoria(evento: ToggleCustomEvent): Promise<void> {
    await this.salva({ promemoriaBollette: evento.detail.checked });
  }

  async cambiaPreavviso(evento: SelectCustomEvent<PreferenzeNotifiche['giorniPreavviso']>): Promise<void> {
    await this.salva({ giorniPreavviso: evento.detail.value });
  }

  private async salva(modifica: Partial<PreferenzeNotifiche>): Promise<void> {
    const attuali = this.preferenze();
    if (!attuali) {
      return;
    }
    const nuove = { ...attuali, ...modifica };
    this.preferenze.set(nuove);
    try {
      this.preferenze.set(await this.notifiche.salvaPreferenze(nuove));
    } catch (errore) {
      this.preferenze.set(attuali);
      await this.mostra(messaggioErrore(errore), 'danger');
    }
  }

  private async caricaDispositivi(): Promise<void> {
    try {
      this.dispositivi.set(await this.notifiche.dispositivi());
    } catch {
      // Offline: l'elenco non si mostra.
      this.dispositivi.set(null);
    }
  }

  private async caricaPreferenze(): Promise<void> {
    this.preferenze.set(null);
    try {
      this.preferenze.set(await this.notifiche.preferenze());
    } catch {
      // Offline: le preferenze non si mostrano.
    }
  }

  private async mostra(messaggio: string, colore: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
