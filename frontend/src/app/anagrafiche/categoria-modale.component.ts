import type { OnInit } from '@angular/core';
import { Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonIcon,
  IonInput,
  IonItem,
  IonLabel,
  IonList,
  IonListHeader,
  IonNote,
  IonSegment,
  IonSegmentButton,
  IonTitle,
  IonToggle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { messaggioErrore } from '../core/errori';
import type { Categoria, TipoCategoria } from '../core/modelli';

import { CategorieService } from './categorie.service';
import { COLORI, NOMI_ICONE, registraIconeAnagrafiche } from './icone';

/** Modale di creazione (senza `categoria`) o modifica di una categoria. Chiude con ruolo 'salvata'. */
@Component({
  selector: 'app-categoria-modale',
  templateUrl: 'categoria-modale.component.html',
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
    IonListHeader,
    IonItem,
    IonLabel,
    IonInput,
    IonSegment,
    IonSegmentButton,
    IonToggle,
    IonIcon,
    IonNote,
  ],
})
export class CategoriaModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(CategorieService);

  /** Categoria da modificare; assente in creazione. */
  readonly categoria = input<Categoria | null>(null);
  /** Tipo proposto in creazione. */
  readonly tipo = input<TipoCategoria>('Uscita');

  readonly icone = NOMI_ICONE;
  readonly colori = COLORI;
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    nome: ['', [Validators.required, Validators.maxLength(60), Validators.pattern(/\S/)]],
    tipo: ['Uscita' as TipoCategoria, Validators.required],
    icona: [null as string | null],
    colore: [null as string | null],
    attiva: [true],
  });

  constructor() {
    registraIconeAnagrafiche();
  }

  ngOnInit(): void {
    const categoria = this.categoria();
    if (categoria) {
      this.form.setValue({
        nome: categoria.nome,
        tipo: categoria.tipo,
        icona: categoria.icona,
        colore: categoria.colore,
        attiva: categoria.attiva,
      });
      if (categoria.diSistema) {
        // Il server rifiuterebbe cambio di tipo e disattivazione: si bloccano già qui.
        this.form.controls.tipo.disable();
        this.form.controls.attiva.disable();
      }
    } else {
      this.form.controls.tipo.setValue(this.tipo());
    }
  }

  scegliIcona(icona: string): void {
    this.form.controls.icona.setValue(this.form.controls.icona.value === icona ? null : icona);
  }

  scegliColore(colore: string | null): void {
    this.form.controls.colore.setValue(colore);
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const valori = this.form.getRawValue();
    const richiesta = { ...valori, nome: valori.nome.trim() };
    const categoria = this.categoria();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvata = categoria
        ? await this.servizio.modifica(categoria.id, richiesta)
        : await this.servizio.crea({ ...richiesta, attiva: null });
      await this.modale.dismiss(salvata, 'salvata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
