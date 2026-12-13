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
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { ArticoloSpesa, ArticoloSpesaRichiesta } from '../core/modelli';

import { ListeSpesaService } from './liste-spesa.service';

const nonVuoto = (controllo: AbstractControl): ValidationErrors | null =>
  String(controllo.value ?? '').trim() ? null : { required: true };

/** Nuovo articolo o modifica, con quantità e nota. Chiude con ruolo 'salvato' e l'articolo. */
@Component({
  selector: 'app-articolo-modale',
  templateUrl: 'articolo-modale.component.html',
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
    IonNote,
  ],
})
export class ArticoloModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(ListeSpesaService);

  readonly listaId = input.required<number>();
  /** Articolo da modificare; assente in creazione. */
  readonly articolo = input<ArticoloSpesa | null>(null);
  /** Nome già scritto nel campo di inserimento rapido. */
  readonly nomeIniziale = input('');

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    nome: ['', [nonVuoto, Validators.maxLength(80)]],
    quantita: ['', Validators.maxLength(30)],
    nota: ['', Validators.maxLength(200)],
  });

  ngOnInit(): void {
    const a = this.articolo();
    this.form.setValue({
      nome: a?.nome ?? this.nomeIniziale(),
      quantita: a?.quantita ?? '',
      nota: a?.nota ?? '',
    });
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    if (this.salvataggio()) {
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.errore.set(this.primoErrore());
      return;
    }
    const v = this.form.getRawValue();
    const richiesta: ArticoloSpesaRichiesta = {
      nome: v.nome.trim(),
      quantita: v.quantita.trim() || null,
      nota: v.nota.trim() || null,
    };

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const esistente = this.articolo();
      const salvato = esistente
        ? await this.servizio.modificaArticolo(this.listaId(), esistente.id, richiesta)
        : await this.servizio.aggiungiArticolo(this.listaId(), richiesta);
      await this.modale.dismiss(salvato, 'salvato');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }

  private primoErrore(): string {
    const c = this.form.controls;
    if (c.nome.invalid) {
      return 'Indica il nome (al massimo 80 caratteri).';
    }
    return c.quantita.invalid ? 'La quantità ha al massimo 30 caratteri.' : 'La nota ha al massimo 200 caratteri.';
  }
}
