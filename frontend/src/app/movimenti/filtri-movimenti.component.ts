import type { OnInit } from '@angular/core';
import { Component, inject, input } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import {
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonItem,
  IonList,
  IonSelect,
  IonSelectOption,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import type { Categoria, FiltriMovimenti, Fornitore, ModalitaPagamento, TipoMovimento } from '../core/modelli';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';

export interface Autore {
  id: number;
  nome: string;
}

/** Sheet dei filtri dell'elenco movimenti. Chiude con ruolo 'applica' e i nuovi filtri (testo escluso). */
@Component({
  selector: 'app-filtri-movimenti',
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-button (click)="azzera()">Azzera</ion-button>
        </ion-buttons>
        <ion-title>Filtri</ion-title>
        <ion-buttons slot="end">
          <ion-button [strong]="true" (click)="applica()">Applica</ion-button>
        </ion-buttons>
      </ion-toolbar>
    </ion-header>
    <ion-content>
      <ion-list [inset]="true" [formGroup]="form">
        <ion-item>
          <ion-select formControlName="tipo" label="Tipo" interface="popover">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            <ion-select-option value="Uscita">Uscite</ion-select-option>
            <ion-select-option value="Entrata">Entrate</ion-select-option>
            <ion-select-option value="Giroconto">Giroconti</ion-select-option>
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-select appLookupRicerca formControlName="categoriaId" label="Categoria">
            <ion-select-option [value]="null">Tutte</ion-select-option>
            @for (c of categorie(); track c.id) {
              <ion-select-option [value]="c.id"
                >{{ c.nome }} ({{ c.tipo === 'Entrata' ? 'E' : 'U' }})</ion-select-option
              >
            }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-select appLookupRicerca formControlName="modalitaId" label="Modalità">
            <ion-select-option [value]="null">Tutte</ion-select-option>
            @for (m of modalita(); track m.id) {
              <ion-select-option [value]="m.id">{{ m.nome }}</ion-select-option>
            }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-select appLookupRicerca formControlName="fornitoreId" label="Fornitore" class="fornitore">
            <ion-select-option [value]="null">Tutti</ion-select-option>
            @for (f of fornitori(); track f.id) {
              <ion-select-option [value]="f.id">{{ f.nome }}{{ f.attiva ? '' : ' (disattivato)' }}</ion-select-option>
            }
          </ion-select>
        </ion-item>
        <ion-item>
          <ion-select formControlName="creatoDa" label="Registrati da" interface="popover">
            <ion-select-option [value]="null">Chiunque</ion-select-option>
            @for (a of autori(); track a.id) {
              <ion-select-option [value]="a.id">{{ a.nome }}</ion-select-option>
            }
          </ion-select>
        </ion-item>
      </ion-list>
    </ion-content>
  `,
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
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
  ],
})
export class FiltriMovimentiComponent implements OnInit {
  private readonly modale = inject(ModalController);

  readonly filtri = input<FiltriMovimenti>({});
  readonly categorie = input<Categoria[]>([]);
  readonly modalita = input<ModalitaPagamento[]>([]);
  /** Anche i disattivati: si filtrano i movimenti passati che li riportano. */
  readonly fornitori = input<Fornitore[]>([]);
  readonly autori = input<Autore[]>([]);

  readonly form = inject(FormBuilder).group({
    tipo: [null as TipoMovimento | null],
    categoriaId: [null as number | null],
    modalitaId: [null as number | null],
    fornitoreId: [null as number | null],
    creatoDa: [null as number | null],
  });

  ngOnInit(): void {
    const f = this.filtri();
    this.form.setValue({
      tipo: f.tipo ?? null,
      categoriaId: f.categoriaId ?? null,
      modalitaId: f.modalitaId ?? null,
      fornitoreId: f.fornitoreId ?? null,
      creatoDa: f.creatoDa ?? null,
    });
  }

  azzera(): void {
    this.form.reset({ tipo: null, categoriaId: null, modalitaId: null, fornitoreId: null, creatoDa: null });
  }

  applica(): Promise<boolean> {
    return this.modale.dismiss(this.form.getRawValue(), 'applica');
  }
}
