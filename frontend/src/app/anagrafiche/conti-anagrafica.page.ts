import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import type { ReorderEndCustomEvent, ViewWillEnter } from '@ionic/angular';
import {
  IonBackButton,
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
  IonNote,
  IonReorder,
  IonReorderGroup,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, cloudOfflineOutline, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { Conto, IntestatarioConto, SaldiConti } from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { ConnettivitaService } from '../core/offline/connettivita.service';
import { serveConnessione } from '../shared/serve-connessione';

import { ContiService } from './conti.service';
import { ContoModaleComponent, ICONA_CONTO } from './conto-modale.component';
import { registraIconeAnagrafiche } from './icone';

/** "Comune della casa", il nome dell'unico intestatario, oppure "Cointestato · Mario, Anna". */
export function descriviIntestatari(intestatari: IntestatarioConto[]): string {
  if (intestatari.length === 0) {
    return 'Comune della casa';
  }
  if (intestatari.length === 1) {
    return intestatari[0].nome;
  }
  return `Cointestato · ${intestatari.map((i) => i.nome).join(', ')}`;
}

/**
 * Impostazioni → Conti: elenco con intestatari e saldo corrente, totale, crea, modifica, elimina/disattiva,
 * riordina. Da non confondere con ripartizione/conti.page ("conti tra membri").
 * Offline mostra gli ultimi dati salvati in sola lettura; le modifiche richiedono la connessione.
 */
@Component({
  selector: 'app-conti-anagrafica',
  templateUrl: 'conti-anagrafica.page.html',
  styleUrls: ['anagrafiche.page.scss'],
  imports: [
    CurrencyPipe,
    DatePipe,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonList,
    IonReorderGroup,
    IonReorder,
    IonItemSliding,
    IonItem,
    IonItemOptions,
    IonItemOption,
    IonIcon,
    IonLabel,
    IonNote,
    IonText,
    IonSkeletonText,
    IonFab,
    IonFabButton,
  ],
})
export class ContiAnagraficaPage implements ViewWillEnter {
  private readonly servizio = inject(ContiService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly connettivita = inject(ConnettivitaService);
  private readonly modali = inject(ModalController);
  private readonly toast = inject(ToastController);

  readonly online = this.connettivita.online;
  readonly conti = signal<Conto[] | null>(null);
  readonly saldi = signal<SaldiConti | null>(null);
  /** Data dei dati mostrati quando arrivano dalla cache (offline); null se dal server. */
  readonly salvatoIl = signal<string | null>(null);
  /** Offline senza dati salvati: la pagina lo dice invece di mostrare un elenco vuoto. */
  readonly nonDisponibile = signal(false);
  private readonly saldoPerId = computed(() => new Map((this.saldi()?.conti ?? []).map((s) => [s.id, s.saldo])));
  private primoIngresso = true;

  readonly descriviIntestatari = descriviIntestatari;

  constructor() {
    addIcons({ add, cloudOfflineOutline, trash });
    registraIconeAnagrafiche();

    effect(() => {
      // Cambio di abitazione, o connessione tornata dopo dati dalla cache: si ricarica dal server.
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      const online = this.connettivita.online();
      if (abitazioneId !== null && (online || untracked(() => this.conti() === null))) {
        void untracked(() => this.carica());
      }
    });
  }

  icona(c: Conto): string {
    return c.icona ?? ICONA_CONTO;
  }

  /** Saldo corrente: calcolato dal server solo per i conti attivi. */
  saldo(c: Conto): number | null {
    return this.saldoPerId().get(c.id) ?? null;
  }

  /** Al ritorno sulla pagina i saldi possono essere cambiati (nuovi movimenti). */
  ionViewWillEnter(): void {
    if (this.primoIngresso) {
      this.primoIngresso = false;
      return;
    }
    if (this.abitazioneCorrente.abitazioneId() !== null) {
      void this.carica();
    }
  }

  async carica(): Promise<void> {
    try {
      const [conti, saldi] = await Promise.all([
        this.servizio.elencoConOrigine({ includiInattivi: true }),
        this.servizio.saldiConOrigine(),
      ]);
      this.conti.set(conti.dati);
      this.saldi.set(saldi.dati);
      this.nonDisponibile.set(false);
      // Se una delle due letture arriva dalla cache si mostra la data più vecchia.
      const date = [conti, saldi].filter((r) => r.origine === 'cache').map((r) => r.salvatoIl ?? '');
      this.salvatoIl.set(date.length > 0 ? date.sort()[0] : null);
    } catch (errore) {
      this.conti.set([]);
      this.saldi.set(null);
      this.salvatoIl.set(null);
      this.nonDisponibile.set(errore instanceof DatiNonDisponibiliOffline);
      if (!this.nonDisponibile()) {
        await this.mostraErrore(errore);
      }
    }
  }

  async apri(conto?: Conto): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const modale = await this.modali.create({
      component: ContoModaleComponent,
      componentProps: { conto: conto ?? null },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvato') {
      await this.carica();
    }
  }

  async elimina(conto: Conto, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      await this.servizio.elimina(conto.id);
      await this.carica();
      const disattivato = this.conti()?.some((c) => c.id === conto.id);
      await this.mostraMessaggio(
        disattivato ? `"${conto.nome}" ha modalità collegate: è stato disattivato.` : `"${conto.nome}" eliminato.`,
      );
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  async riordina(evento: ReorderEndCustomEvent): Promise<void> {
    if (!navigator.onLine) {
      evento.detail.complete(false); // L'ordine torna quello di prima.
      await serveConnessione(this.toast);
      return;
    }
    const riordinati: Conto[] = evento.detail.complete(this.conti() ?? []);
    const voci = riordinati.map((c, indice) => ({ id: c.id, ordine: indice }));
    this.conti.set(riordinati.map((c, indice) => ({ ...c, ordine: indice })));
    try {
      await this.servizio.riordina(voci);
      await this.carica();
    } catch (errore) {
      await this.mostraErrore(errore);
      await this.carica();
    }
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    await this.mostraMessaggio(messaggioErrore(errore), 'danger');
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
