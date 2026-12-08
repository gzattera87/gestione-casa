import { DecimalPipe } from '@angular/common';
import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, FormRecord, ReactiveFormsModule } from '@angular/forms';
import {
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSkeletonText,
  IonTitle,
  IonToggle,
  IonToolbar,
  ToastController,
} from '@ionic/angular';

import { AbitazioniService } from '../abitazioni/abitazioni.service';
import { messaggioErrore } from '../core/errori';
import type { ImpostazioniRipartizione } from '../core/modelli';
import { oggiIso } from '../movimenti/importi';
import { serveConnessione } from '../shared/serve-connessione';

import { RipartizioneService } from './ripartizione.service';

/** Peso intero 0–100, oppure null se il testo non lo è. */
export function leggiPeso(testo: string | number | null | undefined): number | null {
  const pulito = String(testo ?? '').trim();
  if (!/^\d{1,3}$/.test(pulito)) {
    return null;
  }
  const peso = Number(pulito);
  return peso <= 100 ? peso : null;
}

/**
 * Impostazioni → Abitazione → "Ripartizione spese": attivazione, data di inizio e pesi dei membri
 * con l'anteprima in percentuale. Solo l'Amministratore modifica; un Membro vede in sola lettura.
 */
@Component({
  selector: 'app-impostazioni-ripartizione',
  templateUrl: 'impostazioni-ripartizione.page.html',
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonButton,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonInput,
    IonLabel,
    IonNote,
    IonToggle,
    IonSkeletonText,
  ],
})
export class ImpostazioniRipartizionePage {
  private readonly servizio = inject(RipartizioneService);
  private readonly abitazioni = inject(AbitazioniService);
  private readonly toast = inject(ToastController);

  /** Dalla rotta /tabs/impostazioni/abitazioni/:id/ripartizione. */
  readonly id = input.required<string>();
  private readonly abitazioneId = computed(() => Number(this.id()));

  readonly impostazioni = signal<ImpostazioniRipartizione | null>(null);
  readonly amministratore = signal(false);
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    attiva: [false],
    dal: [''],
  });
  /** Pesi per utenteId, come testo del campo. */
  readonly pesi = new FormRecord<FormControl<string>>({});

  private readonly valoriPesi = toSignal(this.pesi.valueChanges, { initialValue: {} as Record<string, string> });

  /** Percentuale di ogni membro con i pesi scritti (null se un peso non è valido o sono tutti zero). */
  readonly percentuali = computed<Record<number, number> | null>(() => {
    this.valoriPesi();
    const quote = this.impostazioni()?.quote ?? [];
    const pesi = quote.map((q) => leggiPeso(this.pesi.controls[String(q.utenteId)]?.value));
    if (pesi.some((p) => p === null)) {
      return null;
    }
    const totale = (pesi as number[]).reduce((s, p) => s + p, 0);
    if (totale === 0) {
      return null;
    }
    return Object.fromEntries(quote.map((q, i) => [q.utenteId, ((pesi[i] as number) * 100) / totale]));
  });

  constructor() {
    effect(() => {
      const id = this.abitazioneId();
      untracked(() => void this.carica(id));
    });
  }

  async carica(id: number): Promise<void> {
    try {
      const [impostazioni, abitazione] = await Promise.all([
        this.servizio.impostazioni(id),
        this.abitazioni.dettaglio(id),
      ]);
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
    const { attiva, dal } = this.form.getRawValue();
    const quote = (this.impostazioni()?.quote ?? []).map((q) => ({
      utenteId: q.utenteId,
      peso: leggiPeso(this.pesi.controls[String(q.utenteId)]?.value),
    }));
    if (attiva && !dal) {
      this.errore.set('Indica la data da cui vale la ripartizione.');
      return;
    }
    if (quote.some((q) => q.peso === null)) {
      this.errore.set('Ogni peso è un numero intero da 0 a 100.');
      return;
    }
    if (quote.every((q) => q.peso === 0)) {
      this.errore.set('Almeno un membro deve avere un peso maggiore di zero.');
      return;
    }

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvate = await this.servizio.salvaImpostazioni(
        { attiva, dal: dal || null, quote: quote.map((q) => ({ utenteId: q.utenteId, peso: q.peso! })) },
        this.abitazioneId(),
      );
      this.applica(salvate);
      const toast = await this.toast.create({ message: 'Ripartizione salvata.', duration: 2000, color: 'success' });
      await toast.present();
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }

  private applica(impostazioni: ImpostazioniRipartizione): void {
    this.impostazioni.set(impostazioni);
    // Alla prima attivazione si propone oggi come data di inizio.
    this.form.setValue({ attiva: impostazioni.attiva, dal: impostazioni.dal ?? oggiIso() });
    for (const nome of Object.keys(this.pesi.controls)) {
      this.pesi.removeControl(nome, { emitEvent: false });
    }
    for (const q of impostazioni.quote) {
      this.pesi.addControl(String(q.utenteId), new FormControl(String(q.peso), { nonNullable: true }), {
        emitEvent: false,
      });
    }
    this.pesi.updateValueAndValidity();
    if (this.amministratore()) {
      this.form.enable();
      this.pesi.enable();
    } else {
      this.form.disable();
      this.pesi.disable();
    }
  }
}
