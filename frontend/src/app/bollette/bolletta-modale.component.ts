import { DecimalPipe } from '@angular/common';
import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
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
  IonListHeader,
  IonNote,
  IonSelect,
  IonSelectOption,
  IonTextarea,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { SIMBOLO_UNITA } from '../anagrafiche/utenze';
import { messaggioErrore } from '../core/errori';
import type { Bolletta, BollettaRichiesta, Utenza } from '../core/modelli';
import { leggiConsumo, leggiImportoConSegno, scriviImporto } from '../movimenti/importi';

import { BolletteService } from './bollette.service';
import { costoUnitario } from './stato';

const importoValido = (controllo: AbstractControl): ValidationErrors | null =>
  leggiImportoConSegno(controllo.value) === null ? { importo: true } : null;

const consumoValido = (controllo: AbstractControl): ValidationErrors | null =>
  controllo.value && leggiConsumo(controllo.value) === null ? { consumo: true } : null;

/**
 * Registrazione e modifica di una bolletta. Il consumo ha il suffisso dell'unità dell'utenza
 * e il costo unitario si aggiorna mentre si scrive. Chiude con ruolo 'salvata' e la bolletta salvata
 * (che può contenere avvisi, es. periodo sovrapposto).
 */
@Component({
  selector: 'app-bolletta-modale',
  templateUrl: 'bolletta-modale.component.html',
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonContent,
    IonList,
    IonListHeader,
    IonItem,
    IonLabel,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonTextarea,
    IonNote,
  ],
})
export class BollettaModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(BolletteService);

  /** Bolletta da modificare; assente in creazione. */
  readonly bolletta = input<Bolletta | null>(null);
  /** Utenze dell'abitazione (anche disattivate, per la bolletta in modifica). */
  readonly utenze = input<Utenza[]>([]);

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    utenzaId: [null as number | null, Validators.required],
    numeroDocumento: ['', Validators.maxLength(40)],
    dataEmissione: [null as string | null],
    periodoDal: ['', Validators.required],
    periodoAl: ['', Validators.required],
    consumo: ['', consumoValido],
    importo: ['', [Validators.required, importoValido]],
    dataScadenza: ['', Validators.required],
    note: ['', Validators.maxLength(500)],
  });

  private readonly valori = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });

  /** Utenze attive, più quella già associata alla bolletta. */
  readonly utenzeProposte = computed(() => this.utenze().filter((u) => u.attiva || u.id === this.bolletta()?.utenzaId));

  readonly utenzaScelta = computed(() => this.utenze().find((u) => u.id === this.valori().utenzaId) ?? null);

  /** Simbolo dell'unità dell'utenza scelta; vuoto per le utenze a canone, che non hanno consumo. */
  readonly unita = computed(() => {
    const utenza = this.utenzaScelta();
    return utenza ? SIMBOLO_UNITA[utenza.unitaMisura] : '';
  });

  readonly costoUnitario = computed(() =>
    costoUnitario(leggiImportoConSegno(this.valori().importo), leggiConsumo(this.valori().consumo)),
  );

  readonly aCredito = computed(() => (leggiImportoConSegno(this.valori().importo) ?? 0) < 0);

  ngOnInit(): void {
    const b = this.bolletta();
    if (b) {
      this.form.setValue({
        utenzaId: b.utenzaId,
        numeroDocumento: b.numeroDocumento ?? '',
        dataEmissione: b.dataEmissione,
        periodoDal: b.periodoDal,
        periodoAl: b.periodoAl,
        consumo: b.consumo === null ? '' : String(b.consumo).replace('.', ','),
        importo: scriviImporto(b.importo),
        dataScadenza: b.dataScadenza,
        note: b.note ?? '',
      });
    } else {
      const attive = this.utenze().filter((u) => u.attiva);
      if (attive.length === 1) {
        this.form.controls.utenzaId.setValue(attive[0].id);
      }
    }
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    const v = this.form.getRawValue();
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.errore.set(v.utenzaId === null ? "Scegli l'utenza." : null);
      return;
    }
    if (v.periodoAl! < v.periodoDal!) {
      this.errore.set("La fine del periodo non può precedere l'inizio.");
      return;
    }

    const richiesta: BollettaRichiesta = {
      utenzaId: v.utenzaId!,
      periodoDal: v.periodoDal!,
      periodoAl: v.periodoAl!,
      importo: leggiImportoConSegno(v.importo)!,
      dataScadenza: v.dataScadenza!,
      consumo: this.unita() ? leggiConsumo(v.consumo) : null,
      numeroDocumento: v.numeroDocumento?.trim() || null,
      dataEmissione: v.dataEmissione || null,
      note: v.note?.trim() || null,
    };
    const bolletta = this.bolletta();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvata = bolletta
        ? await this.servizio.modifica(bolletta.id, richiesta)
        : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvata, 'salvata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
