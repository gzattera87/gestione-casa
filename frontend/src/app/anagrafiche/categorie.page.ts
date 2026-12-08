import { Component, computed, effect, inject, signal } from '@angular/core';
import type { ReorderEndCustomEvent } from '@ionic/angular';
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
import { add, pricetag, speedometerOutline, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { Categoria, Fornitore, ModalitaPagamento, TipoCategoria } from '../core/modelli';
import { serveConnessione } from '../shared/serve-connessione';

import { CategoriaModaleComponent } from './categoria-modale.component';
import { CategorieService } from './categorie.service';
import { FornitoriService } from './fornitori.service';
import { registraIconeAnagrafiche } from './icone';
import { ModalitaPagamentoService } from './modalita-pagamento.service';

/** Impostazioni → Categorie: elenco per tipo, crea, modifica, elimina/disattiva, riordina. */
@Component({
  selector: 'app-categorie',
  templateUrl: 'categorie.page.html',
  styleUrls: ['anagrafiche.page.scss'],
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonSegment,
    IonSegmentButton,
    IonLabel,
    IonList,
    IonReorderGroup,
    IonReorder,
    IonItemSliding,
    IonItem,
    IonItemOptions,
    IonItemOption,
    IonIcon,
    IonNote,
    IonText,
    IonSkeletonText,
    IonFab,
    IonFabButton,
  ],
})
export class CategoriePage {
  private readonly servizio = inject(CategorieService);
  private readonly modalitaService = inject(ModalitaPagamentoService);
  private readonly fornitoriService = inject(FornitoriService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly toast = inject(ToastController);

  readonly tipo = signal<TipoCategoria>('Uscita');
  readonly categorie = signal<Categoria[] | null>(null);
  readonly visibili = computed(() => (this.categorie() ?? []).filter((c) => c.tipo === this.tipo()));

  constructor() {
    addIcons({ add, pricetag, speedometerOutline, trash });
    registraIconeAnagrafiche();

    // Ricarica quando cambia l'abitazione corrente.
    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        void this.carica();
      }
    });
  }

  cambiaTipo(valore: unknown): void {
    if (valore === 'Entrata' || valore === 'Uscita') {
      this.tipo.set(valore);
    }
  }

  async carica(): Promise<void> {
    try {
      this.categorie.set(await this.servizio.elenco({ includiInattive: true }));
    } catch (errore) {
      this.categorie.set([]);
      await this.mostraErrore(errore);
    }
  }

  async apri(categoria?: Categoria): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    // Anche le disattivate: il modale mostra quelle già associate alla categoria.
    // Caricate a parte: se una delle due fallisce il modale ha comunque l'altra.
    const [modalita, fornitori] = await Promise.all([
      this.modalitaService
        .elenco({ includiInattive: true })
        .catch((errore: unknown) => this.elencoVuoto<ModalitaPagamento>(errore)),
      this.fornitoriService
        .elenco({ includiInattive: true })
        .catch((errore: unknown) => this.elencoVuoto<Fornitore>(errore)),
    ]);
    const modale = await this.modali.create({
      component: CategoriaModaleComponent,
      componentProps: { ...(categoria ? { categoria } : { tipo: this.tipo() }), modalita, fornitori },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvata') {
      await this.carica();
    }
  }

  async elimina(categoria: Categoria, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    try {
      await this.servizio.elimina(categoria.id);
      await this.carica();
      const disattivata = this.categorie()?.some((c) => c.id === categoria.id);
      await this.mostraMessaggio(
        disattivata
          ? `"${categoria.nome}" è usata da movimenti: è stata disattivata.`
          : `"${categoria.nome}" eliminata.`,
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
    const riordinate: Categoria[] = evento.detail.complete(this.visibili());
    const voci = riordinate.map((c, indice) => ({ id: c.id, ordine: indice }));
    const ordini = new Map(voci.map((v) => [v.id, v.ordine]));

    // Aggiornamento ottimistico; in caso di errore si ricarica dal server.
    this.categorie.update((tutte) =>
      (tutte ?? [])
        .map((c) => (ordini.has(c.id) ? { ...c, ordine: ordini.get(c.id)! } : c))
        .sort((a, b) => a.ordine - b.ordine || a.nome.localeCompare(b.nome)),
    );
    try {
      await this.servizio.riordina(voci);
    } catch (errore) {
      await this.mostraErrore(errore);
      await this.carica();
    }
  }

  private async elencoVuoto<T>(errore: unknown): Promise<T[]> {
    await this.mostraErrore(errore);
    return [];
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    await this.mostraMessaggio(messaggioErrore(errore), 'danger');
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
