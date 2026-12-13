import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router } from '@angular/router';
import type { RefresherCustomEvent, ViewWillEnter } from '@ionic/angular';
import {
  ActionSheetController,
  AlertController,
  IonBackButton,
  IonButton,
  IonButtons,
  IonCheckbox,
  IonContent,
  IonFab,
  IonFabButton,
  IonHeader,
  IonIcon,
  IonInput,
  IonItem,
  IonItemOption,
  IonItemOptions,
  IonItemSliding,
  IonLabel,
  IonList,
  IonRefresher,
  IonRefresherContent,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import {
  add,
  cloudOfflineOutline,
  create,
  ellipsisVertical,
  logoWhatsapp,
  print,
  trash,
  trashBin,
} from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { ArticoloSpesa, ListaSpesa } from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { ConnettivitaService } from '../core/offline/connettivita.service';
import { serveConnessione } from '../shared/serve-connessione';
import { StatoOfflineComponent } from '../shared/stato-offline/stato-offline.component';

import { ArticoloModaleComponent } from './articolo-modale.component';
import { linkWhatsApp, righeDaAcquistare, testoWhatsApp } from './esportazione-lista';
import { ListeSpesaService } from './liste-spesa.service';
import { consegnaPdf, generaPdfLista } from './pdf-lista';

/**
 * Una lista della spesa: inserimento rapido, spunta, modifica ed eliminazione degli articoli,
 * stampa in PDF, invio su WhatsApp e rimozione degli acquistati. Offline è in sola lettura,
 * ma stampa e condivisione funzionano sui dati salvati.
 */
@Component({
  selector: 'app-lista-spesa',
  templateUrl: 'lista-spesa.page.html',
  styleUrls: ['spesa.scss'],
  imports: [
    DatePipe,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonButton,
    IonInput,
    IonContent,
    IonRefresher,
    IonRefresherContent,
    IonList,
    IonItemSliding,
    IonItem,
    IonItemOptions,
    IonItemOption,
    IonCheckbox,
    IonIcon,
    IonLabel,
    IonText,
    IonSkeletonText,
    IonFab,
    IonFabButton,
    StatoOfflineComponent,
  ],
})
export class ListaSpesaPage implements ViewWillEnter {
  private readonly servizio = inject(ListeSpesaService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly connettivita = inject(ConnettivitaService);
  private readonly router = inject(Router);
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly azioni = inject(ActionSheetController);
  private readonly toast = inject(ToastController);

  /** Parametro di rotta /tabs/spesa/:id. */
  readonly id = input.required<string>();

  readonly lista = signal<ListaSpesa | null>(null);
  /** Data dei dati mostrati quando arrivano dalla cache (offline); null se dal server. */
  readonly salvatoIl = signal<string | null>(null);
  /** Offline e mai aperta su questo dispositivo. */
  readonly nonDisponibile = signal(false);
  /** Lettura fallita senza dati da mostrare. */
  readonly erroreLettura = signal(false);
  /** Testo del campo di inserimento rapido. */
  readonly nuovo = signal('');

  private readonly daAcquistare = computed(() => {
    const lista = this.lista();
    return lista ? righeDaAcquistare(lista).length : 0;
  });
  private readonly acquistati = computed(() => (this.lista()?.articoli.length ?? 0) - this.daAcquistare());

  private richiesta = 0;
  private primoIngresso = true;
  private aggiunta = false;
  /** La lista appartiene all'abitazione con cui è stata aperta. */
  private abitazioneId: number | null = null;

  constructor() {
    addIcons({ add, cloudOfflineOutline, create, ellipsisVertical, logoWhatsapp, print, trash, trashBin });

    effect(() => {
      // Primo caricamento, o connessione tornata dopo dati dalla cache: si ricarica dal server.
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      const online = this.connettivita.online();
      this.id();
      if (abitazioneId !== null && (online || untracked(() => this.lista() === null))) {
        void untracked(() => this.carica());
      }
    });
  }

  /** Al ritorno sulla pagina: un altro membro può aver cambiato la lista. */
  ionViewWillEnter(): void {
    if (this.primoIngresso) {
      this.primoIngresso = false;
      return;
    }
    const corrente = this.abitazioneCorrente.abitazioneId();
    if (this.abitazioneId !== null && corrente !== this.abitazioneId) {
      void this.router.navigateByUrl('/tabs/spesa');
      return;
    }
    void this.carica();
  }

  async aggiorna(evento: RefresherCustomEvent): Promise<void> {
    await this.carica();
    await evento.target.complete();
  }

  /** Invio nel campo rapido: aggiunge solo il nome. */
  async aggiungi(): Promise<void> {
    const nome = this.nuovo().trim();
    if (!nome || this.aggiunta || (await serveConnessione(this.toast))) {
      return;
    }
    this.aggiunta = true;
    try {
      await this.servizio.aggiungiArticolo(this.listaId(), { nome, quantita: null, nota: null });
      this.nuovo.set('');
    } catch (errore) {
      await this.mostraErrore(errore);
    } finally {
      this.aggiunta = false;
    }
    await this.carica();
  }

  /** Nuovo articolo con quantità e nota, o modifica. */
  async apri(articolo?: ArticoloSpesa, sliding?: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding?.close();
    const modale = await this.modali.create({
      component: ArticoloModaleComponent,
      componentProps: {
        listaId: this.listaId(),
        articolo: articolo ?? null,
        nomeIniziale: articolo ? '' : this.nuovo().trim(),
      },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvato') {
      if (!articolo) {
        this.nuovo.set('');
      }
      await this.carica();
    }
  }

  async spunta(articolo: ArticoloSpesa, evento: Event): Promise<void> {
    const casella = evento.target as HTMLIonCheckboxElement;
    const acquistato = casella.checked;
    // La casella segue lo stato della lista, non il tocco: offline o in errore resta com'era.
    casella.checked = articolo.acquistato;
    if (await serveConnessione(this.toast)) {
      return;
    }
    await this.esegui(() => this.servizio.impostaAcquistato(this.listaId(), articolo.id, acquistato));
  }

  async elimina(articolo: ArticoloSpesa, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    await this.esegui(() => this.servizio.eliminaArticolo(this.listaId(), articolo.id));
  }

  async menu(): Promise<void> {
    const vuota = this.daAcquistare() === 0;
    const foglio = await this.azioni.create({
      header: this.lista()?.nome,
      buttons: [
        { text: 'Stampa PDF', icon: 'print', disabled: vuota, handler: () => void this.stampa() },
        // Nel gestore del tocco, senza attese: altrimenti il browser blocca la nuova finestra.
        { text: 'Condividi su WhatsApp', icon: 'logo-whatsapp', disabled: vuota, handler: () => this.condividi() },
        {
          text: 'Rimuovi acquistati',
          icon: 'trash-bin',
          role: 'destructive',
          disabled: this.acquistati() === 0,
          handler: () => void this.rimuoviAcquistati(),
        },
        { text: 'Chiudi', role: 'cancel' },
      ],
    });
    await foglio.present();
  }

  async stampa(): Promise<void> {
    const lista = this.lista();
    if (!lista || this.daAcquistare() === 0) {
      return;
    }
    try {
      await consegnaPdf(await generaPdfLista(lista, new Date()));
    } catch {
      await this.mostraMessaggio('Non è stato possibile creare il PDF.', 'danger');
    }
  }

  condividi(): void {
    const lista = this.lista();
    if (lista && this.daAcquistare() > 0) {
      window.open(linkWhatsApp(testoWhatsApp(lista)), '_blank', 'noopener');
    }
  }

  async rimuoviAcquistati(): Promise<void> {
    if (this.acquistati() === 0 || (await serveConnessione(this.toast))) {
      return;
    }
    const alert = await this.alert.create({
      header: 'Rimuovere gli acquistati?',
      message: `Articoli acquistati da togliere dalla lista: ${this.acquistati()}.`,
      buttons: [
        { text: 'No', role: 'cancel' },
        { text: 'Rimuovi', role: 'destructive' },
      ],
    });
    await alert.present();
    const { role } = await alert.onDidDismiss();
    if (role === 'destructive') {
      await this.esegui(() => this.servizio.rimuoviAcquistati(this.listaId()));
    }
  }

  private listaId(): number {
    return Number(this.id());
  }

  private async esegui(azione: () => Promise<unknown>): Promise<void> {
    try {
      await azione();
    } catch (errore) {
      await this.mostraErrore(errore);
    }
    // Anche dopo un errore: un 404 o un 409 dicono che la lista mostrata non è più aggiornata.
    await this.carica();
  }

  private async carica(): Promise<void> {
    const corrente = this.abitazioneCorrente.abitazioneId();
    if (corrente === null) {
      return;
    }
    this.abitazioneId ??= corrente;
    // Con un'altra abitazione la lista non esiste: si torna all'elenco al rientro sulla pagina.
    if (corrente !== this.abitazioneId) {
      return;
    }
    const numero = ++this.richiesta;
    try {
      const { dati, origine, salvatoIl } = await this.servizio.listaConOrigine(this.listaId());
      if (numero !== this.richiesta) {
        return; // Risposta superata da una richiesta più recente.
      }
      this.lista.set(dati);
      this.salvatoIl.set(origine === 'cache' ? salvatoIl : null);
      this.nonDisponibile.set(false);
      this.erroreLettura.set(false);
    } catch (errore) {
      if (numero !== this.richiesta) {
        return;
      }
      if (errore instanceof DatiNonDisponibiliOffline) {
        this.lista.set(null);
        this.salvatoIl.set(null);
        this.nonDisponibile.set(true);
        return;
      }
      if (errore instanceof HttpErrorResponse && errore.status === 404) {
        await this.mostraMessaggio('La lista non esiste più.', 'medium');
        await this.router.navigateByUrl('/tabs/spesa');
        return;
      }
      this.erroreLettura.set(this.lista() === null);
      await this.mostraErrore(errore);
    }
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    await this.mostraMessaggio(messaggioErrore(errore), 'danger');
  }

  private async mostraMessaggio(messaggio: string, colore: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 4000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
