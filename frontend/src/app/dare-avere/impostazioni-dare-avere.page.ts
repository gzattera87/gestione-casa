import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import {
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonItem,
  IonList,
  IonNote,
  IonSelect,
  IonSelectOption,
  IonSkeletonText,
  IonTitle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';

import { AbitazioniService } from '../abitazioni/abitazioni.service';
import { messaggioErrore } from '../core/errori';
import type { Categoria, ImpostazioniDareAvere, TipoMovimento } from '../core/modelli';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';
import { serveConnessione } from '../shared/serve-connessione';

import { DareAvereService } from './dare-avere.service';

/**
 * Impostazioni → Abitazione → "Dare / Avere": categorie dei movimenti generati dal saldo.
 * Solo l'Amministratore modifica; un Membro vede in sola lettura.
 */
@Component({
  selector: 'app-impostazioni-dare-avere',
  templateUrl: 'impostazioni-dare-avere.page.html',
  imports: [
    ReactiveFormsModule,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonButton,
    IonContent,
    IonList,
    IonItem,
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
    IonNote,
    IonSkeletonText,
  ],
})
export class ImpostazioniDareAverePage {
  private readonly servizio = inject(DareAvereService);
  private readonly abitazioni = inject(AbitazioniService);
  private readonly toast = inject(ToastController);

  /** Dalla rotta /tabs/impostazioni/abitazioni/:id/dare-avere. */
  readonly id = input.required<string>();
  private readonly abitazioneId = computed(() => Number(this.id()));

  readonly impostazioni = signal<ImpostazioniDareAvere | null>(null);
  private readonly categorie = signal<Categoria[]>([]);
  readonly amministratore = signal(false);
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    categoriaDebitiId: [null as number | null],
    categoriaCreditiId: [null as number | null],
  });

  readonly categorieDebiti = computed(() => this.proposte('Uscita', this.impostazioni()?.categoriaDebitiId));
  readonly categorieCrediti = computed(() => this.proposte('Entrata', this.impostazioni()?.categoriaCreditiId));

  constructor() {
    effect(() => {
      const id = this.abitazioneId();
      untracked(() => void this.carica(id));
    });
  }

  async carica(id: number): Promise<void> {
    try {
      const [impostazioni, categorie, abitazione] = await Promise.all([
        this.servizio.impostazioni(id),
        this.servizio.categorie(id),
        this.abitazioni.dettaglio(id),
      ]);
      this.categorie.set(categorie);
      this.amministratore.set(abitazione.ruolo === 'Amministratore');
      this.applica(impostazioni);
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    }
  }

  async salva(): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      this.applica(await this.servizio.salvaImpostazioni(this.form.getRawValue(), this.abitazioneId()));
      const toast = await this.toast.create({ message: 'Categorie salvate.', duration: 2000, color: 'success' });
      await toast.present();
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }

  /** Categorie attive del tipo, più quella già configurata anche se disattivata. */
  private proposte(tipo: TipoMovimento, configurata: number | null | undefined): Categoria[] {
    return this.categorie().filter((c) => c.tipo === tipo && (c.attiva || c.id === configurata));
  }

  private applica(impostazioni: ImpostazioniDareAvere): void {
    this.impostazioni.set(impostazioni);
    this.form.setValue({
      categoriaDebitiId: impostazioni.categoriaDebitiId,
      categoriaCreditiId: impostazioni.categoriaCreditiId,
    });
    if (this.amministratore()) {
      this.form.enable();
    } else {
      this.form.disable();
    }
  }
}
