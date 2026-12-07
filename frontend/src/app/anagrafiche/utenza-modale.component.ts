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
  IonList,
  IonNote,
  IonSelect,
  IonSelectOption,
  IonTitle,
  IonToggle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { ModalitaPagamento, TipoUtenza, UnitaMisura, Utenza, UtenzaRichiesta } from '../core/modelli';

import { ETICHETTE_TIPO_UTENZA, ETICHETTE_UNITA, unitaPredefinita } from './utenze';
import { UtenzeService } from './utenze.service';

/**
 * Modale di creazione (senza `utenza`) o modifica di un'utenza. Cambiando il tipo propone
 * l'unità di misura corrispondente. Chiude con ruolo 'salvata'.
 */
@Component({
  selector: 'app-utenza-modale',
  templateUrl: 'utenza-modale.component.html',
  styleUrls: ['anagrafica-modale.scss'],
  imports: [
    ReactiveFormsModule,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonContent,
    IonList,
    IonItem,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonNote,
  ],
})
export class UtenzaModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(UtenzeService);

  /** Utenza da modificare; assente in creazione. */
  readonly utenza = input<Utenza | null>(null);
  /** Modalità di pagamento dell'abitazione, per la modalità abituale. */
  readonly modalita = input<ModalitaPagamento[]>([]);

  readonly tipi = Object.entries(ETICHETTE_TIPO_UTENZA) as [TipoUtenza, string][];
  readonly unita = Object.entries(ETICHETTE_UNITA) as [UnitaMisura, string][];
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    nome: ['', [Validators.required, Validators.maxLength(60), Validators.pattern(/\S/)]],
    tipo: ['Luce' as TipoUtenza, Validators.required],
    fornitore: ['', Validators.maxLength(80)],
    codiceFornitura: ['', Validators.maxLength(40)],
    unitaMisura: [unitaPredefinita('Luce'), Validators.required],
    modalitaPagamentoId: [null as number | null],
    attiva: [true],
  });

  /** Modalità attive, più quella già associata all'utenza. */
  readonly modalitaProposte = computed(() =>
    this.modalita().filter((m) => m.attiva || m.id === this.utenza()?.modalitaPagamentoId),
  );

  constructor() {
    this.form.controls.tipo.valueChanges.subscribe((tipo) => {
      if (tipo) {
        this.form.controls.unitaMisura.setValue(unitaPredefinita(tipo));
      }
    });
  }

  ngOnInit(): void {
    const u = this.utenza();
    if (u) {
      this.form.setValue(
        {
          nome: u.nome,
          tipo: u.tipo,
          fornitore: u.fornitore ?? '',
          codiceFornitura: u.codiceFornitura ?? '',
          unitaMisura: u.unitaMisura,
          modalitaPagamentoId: u.modalitaPagamentoId,
          attiva: u.attiva,
        },
        { emitEvent: false },
      );
    }
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const v = this.form.getRawValue();
    const richiesta: UtenzaRichiesta = {
      nome: (v.nome ?? '').trim(),
      tipo: v.tipo ?? 'Altro',
      fornitore: v.fornitore?.trim() || null,
      codiceFornitura: v.codiceFornitura?.trim() || null,
      unitaMisura: v.unitaMisura,
      modalitaPagamentoId: v.modalitaPagamentoId,
      attiva: this.utenza() ? v.attiva : null,
    };
    const utenza = this.utenza();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvata = utenza ? await this.servizio.modifica(utenza.id, richiesta) : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvata, 'salvata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
