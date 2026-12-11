import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, effect, inject, signal, untracked } from '@angular/core';
import type { ViewWillEnter } from '@ionic/angular';
import {
  AlertController,
  IonButtons,
  IonCard,
  IonCardContent,
  IonChip,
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
  IonSegment,
  IonSegmentButton,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, arrowUndo, checkmarkDone, create, swapHorizontal, trash } from 'ionicons/icons';

import { CategorieService } from '../anagrafiche/categorie.service';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { ElencoDareAvere, StatoVoceDareAvere, VoceDareAvere } from '../core/modelli';
import { mostraAvvisiSoglia } from '../shared/avvisi-soglia';
import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';
import { serveConnessione } from '../shared/serve-connessione';
import { StatoOfflineComponent } from '../shared/stato-offline/stato-offline.component';

import { DareAvereService } from './dare-avere.service';
import { SaldoModaleComponent } from './saldo-modale.component';
import { VoceModaleComponent } from './voce-modale.component';

/**
 * Scheda Dare/Avere: le proprie voci (Aperte, Saldate, Tutte) con i totali di quelle aperte;
 * salda, annulla saldo, modifica, elimina.
 */
@Component({
  selector: 'app-dare-avere',
  templateUrl: 'dare-avere.page.html',
  styleUrls: ['dare-avere.page.scss'],
  imports: [
    CurrencyPipe,
    DatePipe,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonContent,
    IonSegment,
    IonSegmentButton,
    IonCard,
    IonCardContent,
    IonList,
    IonItemSliding,
    IonItem,
    IonItemOptions,
    IonItemOption,
    IonChip,
    IonIcon,
    IonLabel,
    IonNote,
    IonText,
    IonSkeletonText,
    IonFab,
    IonFabButton,
    SelettoreAbitazioneComponent,
    StatoOfflineComponent,
  ],
})
export class DareAverePage implements ViewWillEnter {
  private readonly servizio = inject(DareAvereService);
  private readonly modalitaService = inject(ModalitaPagamentoService);
  private readonly categorieService = inject(CategorieService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly stato = signal<StatoVoceDareAvere>('aperte');
  readonly elenco = signal<ElencoDareAvere | null>(null);

  private richiesta = 0;
  private primoIngresso = true;

  constructor() {
    addIcons({ add, arrowUndo, checkmarkDone, create, swapHorizontal, trash });

    effect(() => {
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      const stato = this.stato();
      if (abitazioneId !== null) {
        untracked(() => void this.carica(stato));
      }
    });
  }

  /** Al ritorno sulla scheda: i movimenti di saldo possono essere cambiati da un altro dispositivo. */
  ionViewWillEnter(): void {
    if (this.primoIngresso) {
      this.primoIngresso = false;
      return;
    }
    if (this.abitazioneCorrente.abitazioneId() !== null) {
      void this.ricarica();
    }
  }

  filtra(stato: StatoVoceDareAvere): void {
    this.elenco.set(null);
    this.stato.set(stato);
  }

  /** Nuova voce o modifica di una voce aperta. */
  async apri(voce?: VoceDareAvere, sliding?: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding?.close();
    if (voce?.saldata) {
      await this.mostraMessaggio('La voce è saldata: per modificarla annulla prima il saldo.');
      return;
    }
    const modale = await this.modali.create({
      component: VoceModaleComponent,
      componentProps: { voce: voce ?? null },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvata') {
      await this.ricarica();
    }
  }

  async salda(voce: VoceDareAvere, sliding?: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding?.close();
    let componentProps: Record<string, unknown>;
    try {
      // Letti al momento: categorie e impostazioni possono essere cambiate.
      const [impostazioni, categorie, modalita] = await Promise.all([
        this.servizio.impostazioni(),
        this.categorieService.elenco({ includiInattive: true }),
        this.modalitaService.elenco({ includiInattive: true }),
      ]);
      const categoriaId = voce.tipo === 'Debito' ? impostazioni.categoriaDebitiId : impostazioni.categoriaCreditiId;
      componentProps = {
        voce,
        categoria: categorie.find((c) => c.id === categoriaId && c.attiva) ?? null,
        modalita,
        amministratore: this.abitazioneCorrente.abitazione()?.ruolo === 'Amministratore',
        abitazioneId: this.abitazioneCorrente.abitazioneId(),
      };
    } catch (errore) {
      await this.mostraErrore(errore);
      return;
    }
    const modale = await this.modali.create({
      component: SaldoModaleComponent,
      componentProps,
      breakpoints: [0, 0.7, 1],
      initialBreakpoint: 0.7,
    });
    await modale.present();
    const { data, role } = await modale.onWillDismiss<VoceDareAvere>();
    if (role === 'saldata') {
      await mostraAvvisiSoglia(this.toast, data?.avvisiSoglia);
      await this.ricarica();
    }
  }

  async annullaSaldo(voce: VoceDareAvere, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    if (!(await this.conferma('Annullare il saldo?', 'Il movimento collegato verrà eliminato.', 'Annulla saldo'))) {
      return;
    }
    await this.esegui(() => this.servizio.annullaSaldo(voce.id));
  }

  async elimina(voce: VoceDareAvere, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    const messaggio = voce.saldata
      ? 'La voce è saldata: verrà eliminato anche il movimento collegato.'
      : voce.controparte;
    if (!(await this.conferma('Eliminare la voce?', messaggio, 'Elimina'))) {
      return;
    }
    await this.esegui(() => this.servizio.elimina(voce.id));
  }

  private async esegui(azione: () => Promise<unknown>): Promise<void> {
    try {
      await azione();
    } catch (errore) {
      await this.mostraErrore(errore);
    }
    // Anche dopo un errore: un 409 dice che l'elenco mostrato non è più aggiornato.
    await this.ricarica();
  }

  private async conferma(titolo: string, messaggio: string, azione: string): Promise<boolean> {
    const alert = await this.alert.create({
      header: titolo,
      message: messaggio,
      buttons: [
        { text: 'No', role: 'cancel' },
        { text: azione, role: 'destructive' },
      ],
    });
    await alert.present();
    const { role } = await alert.onDidDismiss();
    return role === 'destructive';
  }

  private ricarica(): Promise<void> {
    return this.carica(this.stato());
  }

  private async carica(stato: StatoVoceDareAvere): Promise<void> {
    const numero = ++this.richiesta;
    try {
      const elenco = await this.servizio.elenco(stato);
      if (numero === this.richiesta) {
        this.elenco.set(elenco);
      }
    } catch (errore) {
      if (numero === this.richiesta) {
        this.elenco.set({ voci: [], totali: { debiti: 0, crediti: 0, saldo: 0 } });
        await this.mostraErrore(errore);
      }
    }
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    await this.mostraMessaggio(messaggioErrore(errore), 'danger');
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 4000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
