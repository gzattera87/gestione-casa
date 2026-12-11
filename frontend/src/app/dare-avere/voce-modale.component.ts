import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal } from '@angular/core';
import type { AbstractControl, ValidationErrors } from '@angular/forms';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonLabel,
  IonList,
  IonNote,
  IonSegment,
  IonSegmentButton,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { TipoVoceDareAvere, VoceDareAvere, VoceDareAvereRichiesta } from '../core/modelli';
import { leggiImporto, oggiIso, scriviImporto } from '../movimenti/importi';

import { DareAvereService } from './dare-avere.service';

const importoValido = (controllo: AbstractControl): ValidationErrors | null =>
  leggiImporto(controllo.value) === null ? { importo: true } : null;

const nonVuoto = (controllo: AbstractControl): ValidationErrors | null =>
  String(controllo.value ?? '').trim() ? null : { required: true };

/**
 * Nuova voce dare/avere o modifica di una voce aperta, con i suggerimenti sulle controparti già usate.
 * Chiude con ruolo 'salvata' e la voce.
 */
@Component({
  selector: 'app-voce-modale',
  templateUrl: 'voce-modale.component.html',
  imports: [
    ReactiveFormsModule,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonContent,
    IonSegment,
    IonSegmentButton,
    IonList,
    IonItem,
    IonLabel,
    IonInput,
    IonNote,
  ],
})
export class VoceModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(DareAvereService);

  /** Voce da modificare; assente in creazione. */
  readonly voce = input<VoceDareAvere | null>(null);

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    tipo: ['Debito' as TipoVoceDareAvere],
    controparte: ['', [nonVuoto, Validators.maxLength(80)]],
    importo: ['', [Validators.required, importoValido]],
    data: [oggiIso(), Validators.required],
    descrizione: ['', Validators.maxLength(200)],
  });

  private readonly controparti = signal<string[]>([]);
  private readonly testo = signal('');
  /** Controparti da proporre, tolta quella già scritta per intero. */
  readonly suggerimenti = computed(() => this.controparti().filter((c) => c !== this.testo()));

  private richiesta = 0;

  ngOnInit(): void {
    const v = this.voce();
    if (v) {
      this.form.setValue({
        tipo: v.tipo,
        controparte: v.controparte,
        importo: scriviImporto(v.importo),
        data: v.data,
        descrizione: v.descrizione ?? '',
      });
    }
  }

  /** Mentre si scrive la controparte: suggerisce quelle già usate che contengono il testo. */
  async cerca(testo: string): Promise<void> {
    const numero = ++this.richiesta;
    const cercato = testo.trim();
    this.testo.set(cercato);
    if (!cercato) {
      this.controparti.set([]);
      return;
    }
    try {
      const trovate = await this.servizio.controparti(cercato);
      if (numero === this.richiesta) {
        this.controparti.set(trovate);
      }
    } catch {
      // I suggerimenti sono un aiuto: senza, si scrive il nome per intero.
    }
  }

  scegli(controparte: string): void {
    this.richiesta++;
    this.form.controls.controparte.setValue(controparte);
    this.controparti.set([]);
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.errore.set(this.primoErrore());
      return;
    }
    const v = this.form.getRawValue();
    const richiesta: VoceDareAvereRichiesta = {
      tipo: v.tipo,
      controparte: v.controparte.trim(),
      importo: leggiImporto(v.importo)!,
      data: v.data,
      descrizione: v.descrizione.trim() || null,
    };

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const esistente = this.voce();
      const salvata = esistente
        ? await this.servizio.modifica(esistente.id, richiesta)
        : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvata, 'salvata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }

  private primoErrore(): string {
    const c = this.form.controls;
    if (c.controparte.invalid) {
      return 'Indica la controparte (al massimo 80 caratteri).';
    }
    if (c.importo.invalid) {
      return 'Inserisci un importo maggiore di zero, con al massimo due decimali.';
    }
    return c.data.invalid ? 'Indica la data.' : 'La descrizione ha al massimo 200 caratteri.';
  }
}
