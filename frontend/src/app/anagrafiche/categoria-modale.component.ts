import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import type { AbstractControl, FormControl, FormGroup, ValidationErrors } from '@angular/forms';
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
  IonSelect,
  IonSelectOption,
  IonTitle,
  IonToggle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, trash } from 'ionicons/icons';

import { messaggioErrore } from '../core/errori';
import type {
  Categoria,
  CategoriaRichiesta,
  Fornitore,
  ModalitaPagamento,
  PeriodoSoglia,
  SogliaSpesa,
  TipoCategoria,
} from '../core/modelli';
import { leggiImporto, scriviImporto } from '../movimenti/importi';
import { LookupNuovoDirective, NUOVO, conAggiunte } from '../shared/lookup-nuovo/lookup-nuovo.directive';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';

import { CategorieService } from './categorie.service';
import { COLORI, NOMI_ICONE, registraIconeAnagrafiche } from './icone';

/** Soglie al massimo per categoria (vincolo del server). */
export const MASSIMO_SOGLIE = 4;

/** Una soglia nel modulo: importo e percentuale come testo digitato. */
type FormSoglia = FormGroup<{
  id: FormControl<number | null>;
  periodo: FormControl<PeriodoSoglia>;
  importo: FormControl<string>;
  percentualeAvviso: FormControl<string>;
}>;

const importoValido = (controllo: AbstractControl): ValidationErrors | null =>
  leggiImporto(controllo.value) === null ? { importo: true } : null;

/**
 * Modale di creazione (senza `categoria`) o modifica di una categoria: dati, modalità abituale
 * e, per le uscite, le soglie di spesa. Chiude con ruolo 'salvata'.
 */
@Component({
  selector: 'app-categoria-modale',
  templateUrl: 'categoria-modale.component.html',
  styleUrls: ['anagrafica-modale.scss'],
  imports: [
    LookupNuovoDirective,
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
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonIcon,
    IonNote,
  ],
})
export class CategoriaModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(CategorieService);
  private readonly fb = inject(FormBuilder).nonNullable;

  /** Categoria da modificare; assente in creazione. */
  readonly categoria = input<Categoria | null>(null);
  /** Tipo proposto in creazione. */
  readonly tipo = input<TipoCategoria>('Uscita');
  /** Modalità dell'abitazione, anche disattivate (per mostrare quella già associata). */
  readonly modalita = input<ModalitaPagamento[]>([]);
  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly modalitaNuove = signal<ModalitaPagamento[]>([]);
  readonly modalitaTutte = computed(() => conAggiunte(this.modalita(), this.modalitaNuove()));
  /** Fornitori dell'abitazione, anche disattivati (per mostrare quello già associato). */
  readonly fornitori = input<Fornitore[]>([]);
  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly fornitoriNuovi = signal<Fornitore[]>([]);
  readonly fornitoriTutti = computed(() => conAggiunte(this.fornitori(), this.fornitoriNuovi()));

  /** Valore dell'opzione «+ Nuovo…» dei campi di lookup. */
  readonly nuovo = NUOVO;

  readonly icone = NOMI_ICONE;
  readonly colori = COLORI;
  readonly massimoSoglie = MASSIMO_SOGLIE;
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = this.fb.group({
    nome: ['', [Validators.required, Validators.maxLength(60), Validators.pattern(/\S/)]],
    tipo: ['Uscita' as TipoCategoria, Validators.required],
    icona: [null as string | null],
    colore: [null as string | null],
    attiva: [true],
    modalitaPagamentoId: [null as number | null],
    fornitoreId: [null as number | null],
    importoNascosto: [false],
    soglie: this.fb.array<FormSoglia>([]),
  });

  private readonly tipoForm = toSignal(this.form.controls.tipo.valueChanges, { initialValue: 'Uscita' });
  /** Le soglie esistono solo per le categorie di uscita. */
  readonly uscita = computed(() => this.tipoForm() === 'Uscita');
  /** Numero di soglie nel modulo (il FormArray non è un signal). */
  readonly numeroSoglie = signal(0);

  /** Modalità attive, più quella già associata alla categoria (anche se disattivata). */
  readonly modalitaProposte = computed(() =>
    this.modalitaTutte().filter((m) => m.attiva || m.id === this.categoria()?.modalitaPagamentoId),
  );

  /** Fornitori attivi, più quello già associato alla categoria (anche se disattivato). */
  readonly fornitoriProposti = computed(() =>
    this.fornitoriTutti().filter((f) => f.attiva || f.id === this.categoria()?.fornitoreId),
  );

  constructor() {
    registraIconeAnagrafiche();
    addIcons({ add, trash });

    // Passando a Entrata le soglie si tolgono: il server le rifiuterebbe.
    this.form.controls.tipo.valueChanges.subscribe((tipo) => {
      if (tipo === 'Entrata') {
        this.form.controls.soglie.clear();
        this.numeroSoglie.set(0);
      }
    });
  }

  ngOnInit(): void {
    const categoria = this.categoria();
    if (categoria) {
      this.form.patchValue({
        nome: categoria.nome,
        tipo: categoria.tipo,
        icona: categoria.icona,
        colore: categoria.colore,
        attiva: categoria.attiva,
        modalitaPagamentoId: categoria.modalitaPagamentoId ?? null,
        fornitoreId: categoria.fornitoreId ?? null,
        importoNascosto: categoria.importoNascosto ?? false,
      });
      for (const soglia of categoria.soglie ?? []) {
        this.form.controls.soglie.push(this.nuovaSoglia(soglia));
      }
      this.numeroSoglie.set(this.form.controls.soglie.length);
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

  /** Nuova soglia proposta: Mensile con avviso all'80%, importo da inserire. */
  aggiungiSoglia(): void {
    if (this.form.controls.soglie.length >= MASSIMO_SOGLIE) {
      return;
    }
    this.form.controls.soglie.push(this.nuovaSoglia());
    this.numeroSoglie.set(this.form.controls.soglie.length);
  }

  rimuoviSoglia(indice: number): void {
    this.form.controls.soglie.removeAt(indice);
    this.numeroSoglie.set(this.form.controls.soglie.length);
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
    const richiesta: CategoriaRichiesta = {
      nome: valori.nome.trim(),
      tipo: valori.tipo,
      icona: valori.icona,
      colore: valori.colore,
      attiva: valori.attiva,
      modalitaPagamentoId: valori.modalitaPagamentoId,
      fornitoreId: valori.fornitoreId,
      importoNascosto: valori.importoNascosto,
      soglie:
        valori.tipo === 'Uscita'
          ? valori.soglie.map((s) => ({
              id: s.id,
              periodo: s.periodo,
              importo: leggiImporto(s.importo)!,
              percentualeAvviso: Number(s.percentualeAvviso),
            }))
          : [],
    };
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

  private nuovaSoglia(soglia?: SogliaSpesa): FormSoglia {
    return this.fb.group({
      id: [soglia?.id ?? (null as number | null)],
      periodo: [soglia?.periodo ?? ('Mensile' as PeriodoSoglia), Validators.required],
      importo: [soglia ? scriviImporto(soglia.importo) : '', [Validators.required, importoValido]],
      percentualeAvviso: [
        String(soglia?.percentualeAvviso ?? 80),
        [Validators.required, Validators.pattern(/^\d{1,3}$/), Validators.min(1), Validators.max(100)],
      ],
    });
  }
}
