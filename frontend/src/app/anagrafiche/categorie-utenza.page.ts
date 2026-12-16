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
import { add, pricetags, refresh, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { CategoriaUtenza } from '../core/modelli';
import { ConnettivitaService } from '../core/offline/connettivita.service';
import { serveConnessione } from '../shared/serve-connessione';

import { CategoriaUtenzaModaleComponent } from './categoria-utenza-modale.component';
import { CategorieUtenzaService } from './categorie-utenza.service';

/** Impostazioni → Categorie utenze: elenco con ricerca, crea, modifica, elimina/disattiva, riattiva. Offline in sola lettura. */
@Component({
  selector: 'app-categorie-utenza',
  templateUrl: 'categorie-utenza.page.html',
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
export class CategorieUtenzaPage {
  private readonly servizio = inject(CategorieUtenzaService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly toast = inject(ToastController);

  /** Offline l'elenco è quello salvato e le modifiche sono disabilitate. */
  readonly online = inject(ConnettivitaService).online;
  /** Tutte le categorie, anche le disattivate; null durante il caricamento. */
  readonly categorie = signal<CategoriaUtenza[] | null>(null);
  readonly ricerca = signal('');
  readonly mostraDisattivati = signal(false);

  /** Categorie da mostrare: attive (o anche le disattivate) il cui nome contiene il testo cercato. */
  readonly visibili = computed<CategoriaUtenza[] | null>(() => {
    const elenco = this.categorie();
    if (!elenco) {
      return null;
    }
    const testo = this.ricerca().trim().toLocaleLowerCase('it');
    return elenco.filter(
      (f) => (this.mostraDisattivati() || f.attiva) && (!testo || f.nome.toLocaleLowerCase('it').includes(testo)),
    );
  });

  constructor() {
    addIcons({ add, pricetags, refresh, trash });

    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        void this.carica();
      }
    });
  }

  async carica(): Promise<void> {
    try {
      this.categorie.set(await this.servizio.elenco({ includiInattive: true }));
    } catch (errore) {
      this.categorie.set([]);
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  cerca(testo: string | null | undefined): void {
    this.ricerca.set(testo ?? '');
  }

  async apri(categoria?: CategoriaUtenza): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const modale = await this.modali.create({
      component: CategoriaUtenzaModaleComponent,
      componentProps: { categoria: categoria ?? null },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvato') {
      await this.carica();
    }
  }

  async elimina(categoria: CategoriaUtenza, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      const disattivato = await this.servizio.elimina(categoria.id);
      await this.carica();
      await this.mostraMessaggio(
        disattivato
          ? `"${categoria.nome}" è assegnata a delle utenze: è stata disattivata e non sarà più proposta.`
          : `"${categoria.nome}" eliminata.`,
      );
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  async riattiva(categoria: CategoriaUtenza, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      await this.servizio.modifica(categoria.id, { nome: categoria.nome, attiva: true });
      await this.carica();
      await this.mostraMessaggio(`"${categoria.nome}" riattivata.`);
    } catch (errore) {
      await this.mostraMessaggio(messaggioErrore(errore), 'danger');
    }
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
