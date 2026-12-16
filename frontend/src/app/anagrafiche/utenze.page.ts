import { Component, effect, inject, signal } from '@angular/core';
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
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { CategoriaUtenza, Fornitore, ModalitaPagamento, Utenza } from '../core/modelli';
import { serveConnessione } from '../shared/serve-connessione';

import { CategorieUtenzaService } from './categorie-utenza.service';
import { FornitoriService } from './fornitori.service';
import { ModalitaPagamentoService } from './modalita-pagamento.service';
import { UtenzaModaleComponent } from './utenza-modale.component';
import { COLORE_TIPO_UTENZA, ETICHETTE_TIPO_UTENZA, ICONA_TIPO_UTENZA, registraIconeUtenze } from './utenze';
import { UtenzeService } from './utenze.service';

/** Impostazioni → Utenze: elenco con icona per tipo, crea, modifica, elimina/disattiva. */
@Component({
  selector: 'app-utenze',
  templateUrl: 'utenze.page.html',
  styleUrls: ['anagrafiche.page.scss'],
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonList,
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
export class UtenzePage {
  private readonly servizio = inject(UtenzeService);
  private readonly modalitaService = inject(ModalitaPagamentoService);
  private readonly fornitoriService = inject(FornitoriService);
  private readonly categorieService = inject(CategorieUtenzaService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly toast = inject(ToastController);

  readonly etichette = ETICHETTE_TIPO_UTENZA;
  readonly icone = ICONA_TIPO_UTENZA;
  readonly colori = COLORE_TIPO_UTENZA;
  readonly utenze = signal<Utenza[] | null>(null);
  private readonly modalita = signal<ModalitaPagamento[]>([]);

  constructor() {
    addIcons({ add, trash });
    registraIconeUtenze();

    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        void this.carica();
      }
    });
  }

  async carica(): Promise<void> {
    try {
      const [utenze, modalita] = await Promise.all([
        this.servizio.elenco({ includiInattive: true }),
        this.modalitaService.elenco({ includiInattive: true }),
      ]);
      this.utenze.set(utenze);
      this.modalita.set(modalita);
    } catch (errore) {
      this.utenze.set([]);
      await this.mostraErrore(errore);
    }
  }

  async apri(utenza?: Utenza): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    // Anche i disattivati: il modale mostra quello già indicato sull'utenza.
    let fornitori: Fornitore[] = [];
    let categorie: CategoriaUtenza[] = [];
    try {
      [fornitori, categorie] = await Promise.all([
        this.fornitoriService.elenco({ includiInattive: true }),
        this.categorieService.elenco({ includiInattive: true }),
      ]);
    } catch (errore) {
      await this.mostraErrore(errore);
    }
    const modale = await this.modali.create({
      component: UtenzaModaleComponent,
      componentProps: { utenza: utenza ?? null, modalita: this.modalita(), fornitori, categorie },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvata') {
      await this.carica();
    }
  }

  async elimina(utenza: Utenza, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      await this.servizio.elimina(utenza.id);
      await this.carica();
      const disattivata = this.utenze()?.some((u) => u.id === utenza.id);
      await this.mostraMessaggio(
        disattivata ? `"${utenza.nome}" ha bollette: è stata disattivata.` : `"${utenza.nome}" eliminata.`,
      );
    } catch (errore) {
      await this.mostraErrore(errore);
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
