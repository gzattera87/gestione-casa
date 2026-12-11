import { CurrencyPipe } from '@angular/common';
import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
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
import type { Categoria, ModalitaPagamento, VoceDareAvere } from '../core/modelli';
import { oggiIso } from '../movimenti/importi';
import { LookupNuovoDirective, NUOVO, conAggiunte } from '../shared/lookup-nuovo/lookup-nuovo.directive';

import { DareAvereService } from './dare-avere.service';

/**
 * Segna una voce come saldata. Propone la data di oggi e la modalità abituale della categoria
 * configurata, altrimenti la predefinita. Senza categoria attiva per il tipo della voce mostra
 * l'avviso al posto del modulo. Chiude con ruolo 'saldata' e la voce aggiornata.
 */
@Component({
  selector: 'app-saldo-modale',
  templateUrl: 'saldo-modale.component.html',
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
    IonSelect,
    IonSelectOption,
    IonNote,
  ],
})
export class SaldoModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(DareAvereService);
  private readonly router = inject(Router);

  readonly voce = input.required<VoceDareAvere>();
  /** Categoria attiva configurata per il tipo della voce; null se manca. */
  readonly categoria = input<Categoria | null>(null);
  readonly modalita = input<ModalitaPagamento[]>([]);
  readonly amministratore = input(false);
  readonly abitazioneId = input<number | null>(null);

  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly modalitaNuove = signal<ModalitaPagamento[]>([]);
  /** Valore dell'opzione «+ Nuovo…» dei campi di lookup. */
  readonly nuovo = NUOVO;

  readonly debito = computed(() => this.voce().tipo === 'Debito');

  /** Modalità attive; per incassare un credito non quelle di un altro membro. */
  readonly modalitaProposte = computed(() =>
    conAggiunte(this.modalita(), this.modalitaNuove()).filter(
      (m) => m.attiva && (this.debito() || m.utilizzabilePerEntrate !== false),
    ),
  );

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    data: [oggiIso(), Validators.required],
    modalitaPagamentoId: [null as number | null, Validators.required],
  });

  ngOnInit(): void {
    const ammesse = this.modalitaProposte();
    const proposta =
      ammesse.find((m) => m.id === this.categoria()?.modalitaPagamentoId) ?? ammesse.find((m) => m.predefinita);
    this.form.controls.modalitaPagamentoId.setValue(proposta?.id ?? null);
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async configura(): Promise<void> {
    await this.modale.dismiss(null, 'cancel');
    await this.router.navigateByUrl(`/tabs/impostazioni/abitazioni/${this.abitazioneId()}/dare-avere`);
  }

  async conferma(): Promise<void> {
    const v = this.form.getRawValue();
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.errore.set(v.modalitaPagamentoId === null ? 'Scegli la modalità di pagamento.' : 'Indica la data.');
      return;
    }

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const saldata = await this.servizio.salda(this.voce().id, {
        data: v.data!,
        modalitaPagamentoId: v.modalitaPagamentoId!,
      });
      await this.modale.dismiss(saldata, 'saldata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
