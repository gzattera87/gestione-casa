import { CurrencyPipe, DatePipe } from '@angular/common';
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
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';

import { DareAvereService } from './dare-avere.service';

/**
 * Segna come saldate una o più voci dello stesso tipo e controparte. Propone la data di oggi e la modalità abituale della categoria
 * configurata, altrimenti la predefinita. Senza categoria attiva per il tipo della voce mostra
 * l'avviso al posto del modulo. Chiude con ruolo 'saldata' e la risposta del saldo.
 */
@Component({
  selector: 'app-saldo-modale',
  templateUrl: 'saldo-modale.component.html',
  imports: [
    LookupNuovoDirective,
    CurrencyPipe,
    DatePipe,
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
export class SaldoModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(DareAvereService);
  private readonly router = inject(Router);

  readonly voci = input.required<VoceDareAvere[]>();
  /** Categoria attiva configurata per il tipo delle voci; null se manca. */
  readonly categoria = input<Categoria | null>(null);
  readonly modalita = input<ModalitaPagamento[]>([]);
  readonly amministratore = input(false);
  readonly abitazioneId = input<number | null>(null);

  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly modalitaNuove = signal<ModalitaPagamento[]>([]);
  /** Valore dell'opzione «+ Nuovo…» dei campi di lookup. */
  readonly nuovo = NUOVO;

  readonly debito = computed(() => this.voci()[0].tipo === 'Debito');
  readonly controparte = computed(() => this.voci()[0].controparte);
  /** Somma in centesimi, senza errori di arrotondamento. */
  readonly totale = computed(() => this.voci().reduce((t, v) => t + Math.round(v.importo * 100), 0) / 100);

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
      const richiesta = { data: v.data!, modalitaPagamentoId: v.modalitaPagamentoId! };
      const voci = this.voci();
      const esito =
        voci.length === 1
          ? await this.servizio.salda(voci[0].id, richiesta)
          : await this.servizio.saldaGruppo({ ...richiesta, vociIds: voci.map((x) => x.id) });
      await this.modale.dismiss(esito, 'saldata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
