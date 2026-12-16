import type { OnInit } from '@angular/core';
import { DestroyRef, Directive, inject, input, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgControl } from '@angular/forms';
import { ModalController, ToastController } from '@ionic/angular';

import type { Categoria, CategoriaUtenza, Conto, Fornitore, ModalitaPagamento } from '../../core/modelli';
import { serveConnessione } from '../serve-connessione';

/** Valore speciale dell'opzione «+ Nuovo…»: non è mai un id (gli id sono positivi) e non resta nel campo. */
export const NUOVO = -1;

export type TipoLookup = 'categoria' | 'modalita' | 'fornitore' | 'conto' | 'categoria-utenza';
export type VoceAnagrafica = Categoria | ModalitaPagamento | Fornitore | Conto | CategoriaUtenza;

/** Elenco base più le voci create in linea, per nome come l'elenco del server. */
export function conAggiunte<T extends { id: number; nome: string }>(base: T[], aggiunte: T[]): T[] {
  if (aggiunte.length === 0) {
    return base;
  }
  const nuove = aggiunte.filter((a) => !base.some((b) => b.id === a.id));
  return [...base, ...nuove].sort((a, b) => a.nome.localeCompare(b.nome, 'it', { sensitivity: 'base' }) || a.id - b.id);
}

/**
 * Su un `ion-select` collegato a un form control che sceglie una categoria (anche di utenza), una modalità, un fornitore o un conto
 * aggiunge il comportamento dell'opzione «+ Nuovo…» (`<ion-select-option [value]="nuovo">`): apre la modale
 * di creazione sopra il modulo in corso, e al salvataggio emette la voce creata e la seleziona.
 * Annullando, o offline, il campo torna al valore di prima.
 */
@Directive({ selector: 'ion-select[appLookupNuovo]' })
export class LookupNuovoDirective implements OnInit {
  private readonly modali = inject(ModalController);
  private readonly toast = inject(ToastController);
  private readonly controllo = inject(NgControl);
  private readonly destroyRef = inject(DestroyRef);

  /* eslint-disable @angular-eslint/no-input-rename -- attributi-selettore: appLookupNuovo="categoria" */
  readonly tipo = input.required<TipoLookup>({ alias: 'appLookupNuovo' });
  /** Proprietà aggiuntive per la modale (es. elenchi per la categoria, tipo di categoria). */
  readonly proprieta = input<Record<string, unknown>>({}, { alias: 'lookupProprieta' });
  /* eslint-enable @angular-eslint/no-input-rename */
  /** Voce creata e già selezionata nel campo. */
  readonly creata = output<VoceAnagrafica>();

  private precedente: unknown = null;

  ngOnInit(): void {
    this.precedente = this.controllo.value ?? null;
    this.controllo.valueChanges?.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((valore: unknown) => {
      if (valore === NUOVO) {
        this.controllo.control?.setValue(this.precedente);
        void this.apri();
      } else {
        this.precedente = valore;
      }
    });
  }

  private async apri(): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const tipo = this.tipo();
    // Import dinamico: le modali importano questa direttiva, un import statico creerebbe un ciclo.
    const componente =
      tipo === 'categoria'
        ? (await import('../../anagrafiche/categoria-modale.component')).CategoriaModaleComponent
        : tipo === 'modalita'
          ? (await import('../../anagrafiche/modalita-modale.component')).ModalitaModaleComponent
          : tipo === 'conto'
            ? (await import('../../anagrafiche/conto-modale.component')).ContoModaleComponent
            : tipo === 'categoria-utenza'
              ? (await import('../../anagrafiche/categoria-utenza-modale.component')).CategoriaUtenzaModaleComponent
              : (await import('../../anagrafiche/fornitore-modale.component')).FornitoreModaleComponent;
    const modale = await this.modali.create({ component: componente, componentProps: this.proprieta() });
    await modale.present();
    const { data, role } = await modale.onWillDismiss<VoceAnagrafica>();
    if ((role === 'salvata' || role === 'salvato') && data) {
      this.creata.emit(data);
      this.controllo.control?.setValue(data.id);
    }
  }
}
