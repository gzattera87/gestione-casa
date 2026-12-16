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
  IonTitle,
  IonToggle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { CategoriaUtenza, CategoriaUtenzaRichiesta } from '../core/modelli';

import { CategorieUtenzaService } from './categorie-utenza.service';

/** Lunghezza massima del server (CategoriaUtenza.LunghezzaNome). */
export const LUNGHEZZA_NOME_CATEGORIA_UTENZA = 60;

/** Modale di creazione (senza `categoria`) o modifica di una categoria utenza. Chiude con ruolo 'salvato'. */
@Component({
  selector: 'app-categoria-utenza-modale',
  templateUrl: 'categoria-utenza-modale.component.html',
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
    IonToggle,
    IonNote,
  ],
})
export class CategoriaUtenzaModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(CategorieUtenzaService);

  /** Categoria da modificare; assente in creazione. */
  readonly categoria = input<CategoriaUtenza | null>(null);

  readonly lunghezzaNome = LUNGHEZZA_NOME_CATEGORIA_UTENZA;
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    nome: ['', [Validators.required, Validators.maxLength(LUNGHEZZA_NOME_CATEGORIA_UTENZA), Validators.pattern(/\S/)]],
    attiva: [true],
  });

  ngOnInit(): void {
    const c = this.categoria();
    if (c) {
      this.form.setValue({ nome: c.nome, attiva: c.attiva });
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
    const categoria = this.categoria();
    const richiesta: CategoriaUtenzaRichiesta = {
      nome: (v.nome ?? '').trim(),
      attiva: categoria ? v.attiva : null,
    };

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvato = categoria
        ? await this.servizio.modifica(categoria.id, richiesta)
        : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvato, 'salvato');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
