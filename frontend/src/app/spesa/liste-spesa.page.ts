import { DatePipe } from '@angular/common';
import { Component, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { RefresherCustomEvent, ViewWillEnter } from '@ionic/angular';
import {
  AlertController,
  IonButtons,
  IonContent,
  IonFab,
  IonFabButton,
  IonHeader,
  IonIcon,
  IonItem,
  IonItemOption,
  IonItemOptions,
  IonItemSliding,
  IonLabel,
  IonList,
  IonRefresher,
  IonRefresherContent,
  IonRouterLink,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, cloudOfflineOutline, create, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { ListaSpesaRiepilogo } from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { ConnettivitaService } from '../core/offline/connettivita.service';
import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';
import { serveConnessione } from '../shared/serve-connessione';
import { StatoOfflineComponent } from '../shared/stato-offline/stato-offline.component';

import { ListeSpesaService } from './liste-spesa.service';

/** Scheda Spesa: le liste dell'abitazione con gli articoli ancora da acquistare. */
@Component({
  selector: 'app-liste-spesa',
  templateUrl: 'liste-spesa.page.html',
  styleUrls: ['spesa.scss'],
  imports: [
    DatePipe,
    RouterLink,
    IonRouterLink,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonContent,
    IonRefresher,
    IonRefresherContent,
    IonList,
    IonItemSliding,
    IonItem,
    IonItemOptions,
    IonItemOption,
    IonIcon,
    IonLabel,
    IonText,
    IonSkeletonText,
    IonFab,
    IonFabButton,
    SelettoreAbitazioneComponent,
    StatoOfflineComponent,
  ],
})
export class ListeSpesaPage implements ViewWillEnter {
  private readonly servizio = inject(ListeSpesaService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly connettivita = inject(ConnettivitaService);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly liste = signal<ListaSpesaRiepilogo[] | null>(null);
  /** Data dei dati mostrati quando arrivano dalla cache (offline); null se dal server. */
  readonly salvatoIl = signal<string | null>(null);
  /** Offline senza dati salvati: la pagina lo dice invece di mostrare un elenco vuoto. */
  readonly nonDisponibile = signal(false);

  private richiesta = 0;
  private primoIngresso = true;
  private abitazioneMostrata: number | null = null;

  constructor() {
    addIcons({ add, cloudOfflineOutline, create, trash });

    effect(() => {
      // Cambio di abitazione, o connessione tornata dopo dati dalla cache: si ricarica dal server.
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      const online = this.connettivita.online();
      if (abitazioneId === null) {
        return;
      }
      untracked(() => {
        if (abitazioneId !== this.abitazioneMostrata) {
          this.abitazioneMostrata = abitazioneId;
          this.liste.set(null);
          void this.carica();
        } else if (online) {
          void this.carica();
        }
      });
    });
  }

  /** Al ritorno sulla scheda: un altro membro può aver cambiato le liste. */
  ionViewWillEnter(): void {
    if (this.primoIngresso) {
      this.primoIngresso = false;
      return;
    }
    if (this.abitazioneCorrente.abitazioneId() !== null) {
      void this.carica();
    }
  }

  async aggiorna(evento: RefresherCustomEvent): Promise<void> {
    await this.carica();
    await evento.target.complete();
  }

  async nuova(): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const nome = await this.chiediNome('Nuova lista', '');
    if (nome !== null) {
      await this.esegui(() => this.servizio.crea(nome));
    }
  }

  async rinomina(lista: ListaSpesaRiepilogo, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    const nome = await this.chiediNome('Rinomina lista', lista.nome);
    if (nome !== null) {
      await this.esegui(() => this.servizio.rinomina(lista.id, nome));
    }
  }

  async elimina(lista: ListaSpesaRiepilogo, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    const alert = await this.alert.create({
      header: 'Eliminare la lista?',
      message:
        lista.totale === 0
          ? lista.nome
          : `"${lista.nome}" e i suoi articoli (${lista.totale}) verranno eliminati per tutti i membri.`,
      buttons: [
        { text: 'No', role: 'cancel' },
        { text: 'Elimina', role: 'destructive' },
      ],
    });
    await alert.present();
    const { role } = await alert.onDidDismiss();
    if (role === 'destructive') {
      await this.esegui(() => this.servizio.elimina(lista.id));
    }
  }

  private async chiediNome(titolo: string, nome: string): Promise<string | null> {
    const alert = await this.alert.create({
      header: titolo,
      inputs: [
        { name: 'nome', type: 'text', value: nome, placeholder: 'es. Supermercato', attributes: { maxlength: 50 } },
      ],
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Salva', role: 'confirm' },
      ],
    });
    await alert.present();
    const { role, data } = await alert.onDidDismiss();
    return role === 'confirm' ? String(data?.values?.nome ?? '').trim() : null;
  }

  private async esegui(azione: () => Promise<unknown>): Promise<void> {
    try {
      await azione();
    } catch (errore) {
      await this.mostraErrore(errore);
    }
    // Anche dopo un errore: un 404 o un 409 dicono che l'elenco mostrato non è più aggiornato.
    await this.carica();
  }

  private async carica(): Promise<void> {
    const numero = ++this.richiesta;
    try {
      const { dati, origine, salvatoIl } = await this.servizio.elencoConOrigine();
      if (numero !== this.richiesta) {
        return; // Risposta superata da una richiesta più recente.
      }
      this.liste.set(dati);
      this.salvatoIl.set(origine === 'cache' ? salvatoIl : null);
      this.nonDisponibile.set(false);
    } catch (errore) {
      if (numero !== this.richiesta) {
        return;
      }
      this.liste.update((liste) => liste ?? []);
      if (errore instanceof DatiNonDisponibiliOffline) {
        this.salvatoIl.set(null);
        this.nonDisponibile.set(true);
      } else {
        await this.mostraErrore(errore);
      }
    }
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    const toast = await this.toast.create({
      message: messaggioErrore(errore),
      duration: 4000,
      color: 'danger',
      position: 'bottom',
    });
    await toast.present();
  }
}
