import { Component, computed, effect, inject, signal } from '@angular/core';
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
  IonSearchbar,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToggle,
  IonToolbar,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, refresh, storefront, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { Fornitore } from '../core/modelli';
import { ConnettivitaService } from '../core/offline/connettivita.service';
import { serveConnessione } from '../shared/serve-connessione';

import { FornitoreModaleComponent } from './fornitore-modale.component';
import { FornitoriService } from './fornitori.service';

/** Impostazioni → Fornitori: elenco con ricerca, crea, modifica, elimina/disattiva, riattiva. Offline in sola lettura. */
@Component({
  selector: 'app-fornitori',
  templateUrl: 'fornitori.page.html',
  styleUrls: ['anagrafiche.page.scss'],
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonSearchbar,
    IonList,
    IonItemSliding,
    IonItem,
    IonItemOptions,
    IonItemOption,
    IonIcon,
    IonLabel,
    IonNote,
    IonText,
    IonToggle,
    IonSkeletonText,
    IonFab,
    IonFabButton,
  ],
})
export class FornitoriPage {
  private readonly servizio = inject(FornitoriService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly toast = inject(ToastController);

  /** Offline l'elenco è quello salvato e le modifiche sono disabilitate. */
  readonly online = inject(ConnettivitaService).online;
  /** Tutti i fornitori, anche i disattivati; null durante il caricamento. */
  readonly fornitori = signal<Fornitore[] | null>(null);
  readonly ricerca = signal('');
  readonly mostraDisattivati = signal(false);

  /** Fornitori da mostrare: attivi (o anche i disattivati) il cui nome contiene il testo cercato. */
  readonly visibili = computed<Fornitore[] | null>(() => {
    const elenco = this.fornitori();
    if (!elenco) {
      return null;
    }
    const testo = this.ricerca().trim().toLocaleLowerCase('it');
    return elenco.filter(
      (f) => (this.mostraDisattivati() || f.attiva) && (!testo || f.nome.toLocaleLowerCase('it').includes(testo)),
    );
  });

  constructor() {
    addIcons({ add, refresh, storefront, trash });

    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        void this.carica();
      }
    });
  }

  async carica(): Promise<void> {
    try {
      this.fornitori.set(await this.servizio.elenco({ includiInattive: true }));
    } catch (errore) {
      this.fornitori.set([]);
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  cerca(testo: string | null | undefined): void {
    this.ricerca.set(testo ?? '');
  }

  async apri(fornitore?: Fornitore): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const modale = await this.modali.create({
      component: FornitoreModaleComponent,
      componentProps: { fornitore: fornitore ?? null },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvato') {
      await this.carica();
    }
  }

  async elimina(fornitore: Fornitore, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      const disattivato = await this.servizio.elimina(fornitore.id);
      await this.carica();
      await this.mostraMessaggio(
        disattivato
          ? `"${fornitore.nome}" è usato: è stato disattivato e non sarà più proposto.`
          : `"${fornitore.nome}" eliminato.`,
      );
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  async riattiva(fornitore: Fornitore, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      await this.servizio.modifica(fornitore.id, { nome: fornitore.nome, note: fornitore.note, attiva: true });
      await this.carica();
      await this.mostraMessaggio(`"${fornitore.nome}" riattivato.`);
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
