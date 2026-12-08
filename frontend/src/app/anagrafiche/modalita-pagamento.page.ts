import { CurrencyPipe } from '@angular/common';
import { Component, computed, effect, inject, signal } from '@angular/core';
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
import { add, star, starOutline, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { ModalitaPagamento, Saldi } from '../core/modelli';
import { serveConnessione } from '../shared/serve-connessione';

import { ETICHETTE_TIPO_MODALITA, ICONA_TIPO_MODALITA, registraIconeAnagrafiche } from './icone';
import { ModalitaModaleComponent } from './modalita-modale.component';
import { ModalitaPagamentoService } from './modalita-pagamento.service';

/** Impostazioni → Modalità di pagamento: elenco, crea, modifica, predefinita, elimina/disattiva, riordina. */
@Component({
  selector: 'app-modalita-pagamento',
  templateUrl: 'modalita-pagamento.page.html',
  styleUrls: ['anagrafiche.page.scss'],
  imports: [
    CurrencyPipe,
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
export class ModalitaPagamentoPage implements ViewWillEnter {
  private readonly servizio = inject(ModalitaPagamentoService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly toast = inject(ToastController);

  readonly etichette = ETICHETTE_TIPO_MODALITA;
  readonly modalita = signal<ModalitaPagamento[] | null>(null);
  readonly saldi = signal<Saldi | null>(null);
  private readonly saldoPerId = computed(() => new Map((this.saldi()?.modalita ?? []).map((s) => [s.id, s.saldo])));
  private primoIngresso = true;

  constructor() {
    addIcons({ add, star, starOutline, trash });
    registraIconeAnagrafiche();

    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        void this.carica();
      }
    });
  }

  icona(m: ModalitaPagamento): string {
    return m.icona ?? ICONA_TIPO_MODALITA[m.tipo];
  }

  nomeConto(id: number | null): string | null {
    return id === null ? null : (this.modalita()?.find((m) => m.id === id)?.nome ?? null);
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

  /** Saldo corrente: calcolato dal server solo per le modalità attive. */
  saldo(m: ModalitaPagamento): number | null {
    return this.saldoPerId().get(m.id) ?? null;
  }

  async carica(): Promise<void> {
    try {
      const [modalita, saldi] = await Promise.all([
        this.servizio.elenco({ includiInattive: true }),
        this.servizio.saldi(),
      ]);
      this.modalita.set(modalita);
      this.saldi.set(saldi);
    } catch (errore) {
      this.modalita.set([]);
      await this.mostraErrore(errore);
    }
  }

  async apri(modalita?: ModalitaPagamento): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const modale = await this.modali.create({
      component: ModalitaModaleComponent,
      componentProps: { modalita: modalita ?? null, tutte: this.modalita() ?? [] },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvata') {
      await this.carica();
    }
  }

  async impostaPredefinita(modalita: ModalitaPagamento, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      await this.servizio.impostaPredefinita(modalita.id);
      await this.carica();
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  async elimina(modalita: ModalitaPagamento, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      await this.servizio.elimina(modalita.id);
      await this.carica();
      const disattivata = this.modalita()?.some((m) => m.id === modalita.id);
      await this.mostraMessaggio(
        disattivata ? `"${modalita.nome}" è usata da movimenti: è stata disattivata.` : `"${modalita.nome}" eliminata.`,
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
    const riordinate: ModalitaPagamento[] = evento.detail.complete(this.modalita() ?? []);
    const voci = riordinate.map((m, indice) => ({ id: m.id, ordine: indice }));
    this.modalita.set(riordinate.map((m, indice) => ({ ...m, ordine: indice })));
    try {
      await this.servizio.riordina(voci);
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
