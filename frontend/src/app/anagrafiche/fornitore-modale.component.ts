import type { OnInit } from '@angular/core';
import { Component, inject, input, signal } from '@angular/core';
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
  IonTextarea,
  IonTitle,
  IonToggle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { Fornitore, FornitoreRichiesta } from '../core/modelli';

import { FornitoriService } from './fornitori.service';

/** Lunghezze massime del server (Fornitore.LunghezzaNome, Fornitore.LunghezzaNote). */
export const LUNGHEZZA_NOME_FORNITORE = 80;
export const LUNGHEZZA_NOTE_FORNITORE = 500;

/** Modale di creazione (senza `fornitore`) o modifica di un fornitore. Chiude con ruolo 'salvato'. */
@Component({
  selector: 'app-fornitore-modale',
  templateUrl: 'fornitore-modale.component.html',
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
    IonTextarea,
    IonToggle,
    IonNote,
  ],
})
export class FornitoreModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(FornitoriService);

  /** Fornitore da modificare; assente in creazione. */
  readonly fornitore = input<Fornitore | null>(null);

  readonly lunghezzaNome = LUNGHEZZA_NOME_FORNITORE;
  readonly lunghezzaNote = LUNGHEZZA_NOTE_FORNITORE;
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    nome: ['', [Validators.required, Validators.maxLength(LUNGHEZZA_NOME_FORNITORE), Validators.pattern(/\S/)]],
    note: ['', Validators.maxLength(LUNGHEZZA_NOTE_FORNITORE)],
    attiva: [true],
  });

  ngOnInit(): void {
    const f = this.fornitore();
    if (f) {
      this.form.setValue({ nome: f.nome, note: f.note ?? '', attiva: f.attiva });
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
    const note = (v.note ?? '').trim();
    const fornitore = this.fornitore();
    const richiesta: FornitoreRichiesta = {
      nome: (v.nome ?? '').trim(),
      note: note || null,
      attiva: fornitore ? v.attiva : null,
    };

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvato = fornitore
        ? await this.servizio.modifica(fornitore.id, richiesta)
        : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvato, 'salvato');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
