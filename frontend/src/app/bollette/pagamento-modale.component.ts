import { CurrencyPipe } from '@angular/common';
import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal } from '@angular/core';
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
  IonSelect,
  IonSelectOption,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { Bolletta, ModalitaPagamento } from '../core/modelli';
import { oggiIso } from '../movimenti/importi';
import { LookupNuovoDirective, NUOVO, conAggiunte } from '../shared/lookup-nuovo/lookup-nuovo.directive';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';

import { BolletteService } from './bollette.service';
import { importoMovimento } from './stato';

/**
 * Segna una bolletta come pagata. Propone la data di oggi e la modalità abituale dell'utenza,
 * in mancanza quella della categoria di sistema ("Utenze" o "Rimborsi utenze"), infine la predefinita
 * (sempre tra le attive). Chiude con ruolo 'pagata' e la bolletta aggiornata.
 */
@Component({
  selector: 'app-pagamento-modale',
  templateUrl: 'pagamento-modale.component.html',
  imports: [
    LookupNuovoDirective,
    CurrencyPipe,
    ReactiveFormsModule,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonContent,
    IonList,
    IonItem,
    IonLabel,
    IonInput,
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
    IonNote,
  ],
})
export class PagamentoModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(BolletteService);

  readonly bolletta = input.required<Bolletta>();
  readonly modalita = input<ModalitaPagamento[]>([]);
  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly modalitaNuove = signal<ModalitaPagamento[]>([]);
  readonly modalitaTutte = computed(() => conAggiunte(this.modalita(), this.modalitaNuove()));

  /** Valore dell'opzione «+ Nuovo…» dei campi di lookup. */
  readonly nuovo = NUOVO;
  /** Modalità abituale dell'utenza della bolletta, se indicata. */
  readonly modalitaAbitualeId = input<number | null>(null);
  /** Modalità abituale della categoria in cui finirà il movimento ("Utenze" o "Rimborsi utenze"). */
  readonly modalitaCategoriaId = input<number | null>(null);

  /** Importo che verrà registrato nel movimento. */
  readonly importoRegistrato = computed(() => importoMovimento(this.bolletta()));
  /** Il movimento differisce dalla bolletta (quota di conguaglio sottratta, o credito in valore assoluto). */
  readonly importoDiverso = computed(() => this.importoRegistrato() !== this.bolletta().importo);

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    data: [oggiIso(), Validators.required],
    modalitaPagamentoId: [null as number | null, Validators.required],
  });

  readonly modalitaProposte = computed(() => this.modalitaTutte().filter((m) => m.attiva));

  ngOnInit(): void {
    const attive = this.modalitaProposte();
    const proposta =
      attive.find((m) => m.id === this.modalitaAbitualeId()) ??
      attive.find((m) => m.id === this.modalitaCategoriaId()) ??
      attive.find((m) => m.predefinita) ??
      null;
    this.form.controls.modalitaPagamentoId.setValue(proposta?.id ?? null);
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async conferma(): Promise<void> {
    const v = this.form.getRawValue();
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.errore.set(v.modalitaPagamentoId === null ? 'Scegli la modalità di pagamento.' : null);
      return;
    }

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const pagata = await this.servizio.paga(this.bolletta().id, {
        data: v.data!,
        modalitaPagamentoId: v.modalitaPagamentoId!,
      });
      await this.modale.dismiss(pagata, 'pagata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
