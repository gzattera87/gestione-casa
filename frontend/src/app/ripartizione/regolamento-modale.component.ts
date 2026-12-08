import type { OnInit } from '@angular/core';
import { Component, inject, input, signal } from '@angular/core';
import type { AbstractControl, ValidationErrors } from '@angular/forms';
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
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { Regolamento, RegolamentoRichiesta } from '../core/modelli';
import { leggiImporto, oggiIso, scriviImporto } from '../movimenti/importi';

import { RipartizioneService } from './ripartizione.service';

/** Persona che può dare o ricevere un regolamento (membro attuale o ex membro con saldo). */
export interface PersonaConti {
  utenteId: number;
  nome: string;
}

/** Regolamento proposto da un trasferimento suggerito. */
export interface PropostaRegolamento {
  daUtenteId: number;
  aUtenteId: number;
  importo: number;
}

const importoValido = (controllo: AbstractControl): ValidationErrors | null =>
  leggiImporto(controllo.value) === null ? { importo: true } : null;

/**
 * Registrazione e modifica di un regolamento ("Anna ha dato 120 € a Mario"). Da un trasferimento
 * suggerito si apre già compilato con la data di oggi. Chiude con ruolo 'salvato'.
 */
@Component({
  selector: 'app-regolamento-modale',
  templateUrl: 'regolamento-modale.component.html',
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
    IonNote,
  ],
})
export class RegolamentoModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(RipartizioneService);

  readonly regolamento = input<Regolamento | null>(null);
  readonly proposta = input<PropostaRegolamento | null>(null);
  readonly persone = input<PersonaConti[]>([]);

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    daUtenteId: [null as number | null, Validators.required],
    aUtenteId: [null as number | null, Validators.required],
    importo: ['', [Validators.required, importoValido]],
    data: [oggiIso(), Validators.required],
    nota: ['', Validators.maxLength(200)],
  });

  ngOnInit(): void {
    const r = this.regolamento();
    const p = this.proposta();
    if (r) {
      this.form.setValue({
        daUtenteId: r.daUtenteId,
        aUtenteId: r.aUtenteId,
        importo: scriviImporto(r.importo),
        data: r.data,
        nota: r.nota ?? '',
      });
    } else if (p) {
      this.form.patchValue({ daUtenteId: p.daUtenteId, aUtenteId: p.aUtenteId, importo: scriviImporto(p.importo) });
    }
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    const v = this.form.getRawValue();
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.errore.set(null);
      return;
    }
    if (v.daUtenteId === v.aUtenteId) {
      this.errore.set('Chi dà e chi riceve devono essere persone diverse.');
      return;
    }

    const richiesta: RegolamentoRichiesta = {
      daUtenteId: v.daUtenteId!,
      aUtenteId: v.aUtenteId!,
      importo: leggiImporto(v.importo)!,
      data: v.data ?? oggiIso(),
      nota: v.nota?.trim() || null,
    };
    const regolamento = this.regolamento();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvato = regolamento
        ? await this.servizio.modificaRegolamento(regolamento.id, richiesta)
        : await this.servizio.creaRegolamento(richiesta);
      await this.modale.dismiss(salvato, 'salvato');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
