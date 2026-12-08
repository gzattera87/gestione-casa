import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal, viewChild } from '@angular/core';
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
  IonNote,
  IonSegment,
  IonSegmentButton,
  IonSelect,
  IonSelectOption,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { Categoria, ModalitaPagamento, Movimento, MovimentoRichiesta, TipoMovimento } from '../core/modelli';

import { leggiImporto, oggiIso, scriviImporto } from './importi';
import { MovimentiService } from './movimenti.service';

const importoValido = (controllo: AbstractControl): ValidationErrors | null =>
  leggiImporto(controllo.value) === null ? { importo: true } : null;

/**
 * Inserimento rapido e modifica di un movimento. In creazione propone tipo Uscita,
 * data di oggi e modalità predefinita, con il focus sull'importo. Chiude con ruolo 'salvato'.
 */
@Component({
  selector: 'app-movimento-modale',
  templateUrl: 'movimento-modale.component.html',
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
    IonLabel,
    IonList,
    IonItem,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonNote,
  ],
})
export class MovimentoModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(MovimentiService);

  /** Movimento da modificare; assente in creazione. */
  readonly movimento = input<Movimento | null>(null);
  readonly categorie = input<Categoria[]>([]);
  readonly modalita = input<ModalitaPagamento[]>([]);

  private readonly campoImporto = viewChild<IonInput>('importo');

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    tipo: ['Uscita' as TipoMovimento, Validators.required],
    importo: ['', [Validators.required, importoValido]],
    data: [oggiIso(), Validators.required],
    categoriaId: [null as number | null],
    modalitaPagamentoId: [null as number | null, Validators.required],
    modalitaDestinazioneId: [null as number | null],
    descrizione: ['', Validators.maxLength(200)],
  });

  private readonly tipoForm = toSignal(this.form.controls.tipo.valueChanges, {
    initialValue: 'Uscita' as TipoMovimento,
  });
  readonly tipo = computed(() => this.tipoForm() ?? 'Uscita');
  readonly giroconto = computed(() => this.tipo() === 'Giroconto');

  /** Categorie attive del tipo scelto, più quella già associata al movimento (anche se disattivata). */
  readonly categorieProposte = computed(() =>
    this.categorie().filter((c) => c.tipo === this.tipo() && (c.attiva || c.id === this.movimento()?.categoriaId)),
  );

  /** Modalità attive, più quelle già associate al movimento. */
  readonly modalitaProposte = computed(() => {
    const m = this.movimento();
    return this.modalita().filter(
      (x) => x.attiva || x.id === m?.modalitaPagamentoId || x.id === m?.modalitaDestinazioneId,
    );
  });

  /** L'utente ha scelto la modalità a mano: la categoria non la cambia più. */
  private modalitaToccata = false;

  constructor() {
    // Nel nuovo movimento la categoria propone la sua modalità abituale (o la predefinita).
    this.form.controls.categoriaId.valueChanges.subscribe((categoriaId) => {
      if (!this.movimento() && !this.modalitaToccata) {
        this.form.controls.modalitaPagamentoId.setValue(this.modalitaProposta(categoriaId));
      }
    });
    this.form.controls.tipo.valueChanges.subscribe((tipo) => {
      const categoria = this.categorie().find((c) => c.id === this.form.controls.categoriaId.value);
      if (tipo === 'Giroconto' || (categoria && categoria.tipo !== tipo)) {
        this.form.controls.categoriaId.setValue(null);
      }
      if (tipo !== 'Giroconto') {
        this.form.controls.modalitaDestinazioneId.setValue(null);
      }
    });
  }

  ngOnInit(): void {
    const m = this.movimento();
    if (m) {
      this.form.setValue({
        tipo: m.tipo,
        importo: scriviImporto(m.importo),
        data: m.data,
        categoriaId: m.categoriaId,
        modalitaPagamentoId: m.modalitaPagamentoId,
        modalitaDestinazioneId: m.modalitaDestinazioneId,
        descrizione: m.descrizione ?? '',
      });
    } else {
      this.form.controls.modalitaPagamentoId.setValue(this.modalitaProposta(null));
    }
  }

  /** Scelta della modalità dall'utente (ionChange non scatta per i valori impostati dal codice). */
  modalitaScelta(): void {
    this.modalitaToccata = true;
  }

  /** Modalità abituale della categoria se attiva, altrimenti la predefinita dell'abitazione. */
  private modalitaProposta(categoriaId: number | null): number | null {
    const abituale = this.categorie().find((c) => c.id === categoriaId)?.modalitaPagamentoId;
    const attive = this.modalita().filter((x) => x.attiva);
    return (attive.find((x) => x.id === abituale) ?? attive.find((x) => x.predefinita))?.id ?? null;
  }

  /** Lifecycle Ionic: la modale è visibile, il focus va sull'importo. */
  ionViewDidEnter(): void {
    void this.campoImporto()?.setFocus();
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    const v = this.form.getRawValue();
    const giroconto = v.tipo === 'Giroconto';
    const mancante = giroconto ? !v.modalitaDestinazioneId : !v.categoriaId;
    if (this.form.invalid || mancante) {
      this.form.markAllAsTouched();
      this.errore.set(mancante ? (giroconto ? 'Scegli la modalità di destinazione.' : 'Scegli la categoria.') : null);
      return;
    }
    if (giroconto && v.modalitaDestinazioneId === v.modalitaPagamentoId) {
      this.errore.set('Origine e destinazione devono essere diverse.');
      return;
    }

    const richiesta: MovimentoRichiesta = {
      tipo: v.tipo ?? 'Uscita',
      data: v.data ?? oggiIso(),
      importo: leggiImporto(v.importo)!,
      categoriaId: giroconto ? null : v.categoriaId,
      modalitaPagamentoId: v.modalitaPagamentoId!,
      modalitaDestinazioneId: giroconto ? v.modalitaDestinazioneId : null,
      descrizione: v.descrizione?.trim() || null,
    };
    const movimento = this.movimento();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvato = movimento
        ? await this.servizio.modifica(movimento.id, richiesta)
        : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvato, 'salvato');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
