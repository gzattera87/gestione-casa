import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal } from '@angular/core';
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
  IonListHeader,
  IonNote,
  IonSegment,
  IonSegmentButton,
  IonSelect,
  IonSelectOption,
  IonTitle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';
import { map, startWith } from 'rxjs';

import { messaggioErrore } from '../core/errori';
import type {
  Categoria,
  Fornitore,
  FrequenzaRicorrenza,
  ModalitaPagamento,
  Ricorrenza,
  RicorrenzaRichiesta,
  TipoMovimento,
  Utenza,
} from '../core/modelli';
import { leggiImporto, oggiIso, scriviImporto } from '../movimenti/importi';
import { dataBreve, primeDate, testoRipetizione } from '../shared/calendario-ricorrenza';
import { LookupNuovoDirective, NUOVO, conAggiunte } from '../shared/lookup-nuovo/lookup-nuovo.directive';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';

import { RicorrenzeService } from './ricorrenze.service';

/** Come finisce la ricorrenza: mai, a una data o dopo un numero di occorrenze (le rate). */
export type FineRicorrenza = 'Nessuna' | 'Data' | 'Numero';

const importoValido = (controllo: AbstractControl): ValidationErrors | null =>
  leggiImporto(controllo.value) === null ? { importo: true } : null;

const UNITA: Record<FrequenzaRicorrenza, [string, string]> = {
  Settimanale: ['settimana', 'settimane'],
  Mensile: ['mese', 'mesi'],
  Annuale: ['anno', 'anni'],
};

/**
 * Creazione e modifica di un movimento ricorrente: i dati del movimento e la ripetizione, con
 * l'anteprima delle prossime 3 date. Chiude con ruolo 'salvato'.
 */
@Component({
  selector: 'app-ricorrenza-modale',
  templateUrl: 'ricorrenza-modale.component.html',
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
    IonSegment,
    IonSegmentButton,
    IonLabel,
    IonList,
    IonListHeader,
    IonItem,
    IonInput,
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
    IonNote,
  ],
})
export class RicorrenzaModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(RicorrenzeService);

  /** Ricorrenza da modificare; assente in creazione. */
  readonly ricorrenza = input<Ricorrenza | null>(null);
  readonly categorie = input<Categoria[]>([]);
  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly categorieNuove = signal<Categoria[]>([]);
  readonly categorieTutte = computed(() => conAggiunte(this.categorie(), this.categorieNuove()));
  readonly modalita = input<ModalitaPagamento[]>([]);
  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly modalitaNuove = signal<ModalitaPagamento[]>([]);
  readonly modalitaTutte = computed(() => conAggiunte(this.modalita(), this.modalitaNuove()));
  /** Anche i disattivati: il modale mostra quello già indicato nella ricorrenza. */
  readonly fornitori = input<Fornitore[]>([]);
  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly fornitoriNuovi = signal<Fornitore[]>([]);
  readonly fornitoriTutti = computed(() => conAggiunte(this.fornitori(), this.fornitoriNuovi()));

  /** Valore dell'opzione «+ Nuovo…» dei campi di lookup. */
  readonly nuovo = NUOVO;
  readonly proprietaCategoria = computed(() => ({
    tipo: this.tipo(),
    modalita: this.modalitaTutte(),
    fornitori: this.fornitoriTutti(),
  }));
  /** Anche le disattivate: il modale mostra quella già collegata alla ricorrenza. */
  readonly utenze = input<Utenza[]>([]);

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    nome: ['', [Validators.required, Validators.maxLength(80)]],
    tipo: ['Uscita' as TipoMovimento, Validators.required],
    importo: ['', [Validators.required, importoValido]],
    categoriaId: [null as number | null],
    modalitaPagamentoId: [null as number | null, Validators.required],
    modalitaDestinazioneId: [null as number | null],
    fornitoreId: [null as number | null],
    /** Solo per le uscite: ogni occorrenza registra una bolletta dell'utenza. */
    utenzaId: [null as number | null],
    descrizione: ['', Validators.maxLength(200)],
    frequenza: ['Mensile' as FrequenzaRicorrenza, Validators.required],
    intervallo: [1, [Validators.required, Validators.min(1), Validators.max(52)]],
    dataInizio: [oggiIso(), Validators.required],
    fine: ['Nessuna' as FineRicorrenza],
    dataFine: [null as string | null],
    numeroOccorrenze: [null as number | null, [Validators.min(1), Validators.max(600)]],
  });

  private readonly valori = toSignal(
    this.form.valueChanges.pipe(
      startWith(null),
      map(() => this.form.getRawValue()),
    ),
    { initialValue: this.form.getRawValue() },
  );

  readonly tipo = computed(() => this.valori().tipo ?? 'Uscita');
  readonly giroconto = computed(() => this.tipo() === 'Giroconto');
  readonly fine = computed(() => this.valori().fine ?? 'Nessuna');
  /** Uscita collegata a un'utenza: niente categoria né fornitore, si registrano bollette. */
  readonly utenzaCollegata = computed<Utenza | null>(() => {
    const utenzaId = this.valori().utenzaId;
    return this.tipo() === 'Uscita' && utenzaId != null ? (this.utenze().find((u) => u.id === utenzaId) ?? null) : null;
  });
  readonly collegata = computed(() => this.tipo() === 'Uscita' && this.valori().utenzaId != null);

  /** Etichetta dell'intervallo: "mese"/"mesi" secondo frequenza e numero. */
  readonly unita = computed(() => {
    const v = this.valori();
    const [singolare, plurale] = UNITA[v.frequenza ?? 'Mensile'];
    return Number(v.intervallo) === 1 ? singolare : plurale;
  });

  /** Prime 3 date della ripetizione (dalla data di inizio), in formato dd/MM/yyyy. */
  readonly anteprima = computed(() => {
    const v = this.valori();
    const intervallo = Number(v.intervallo);
    if (!v.dataInizio || !v.frequenza || !Number.isInteger(intervallo) || intervallo < 1 || intervallo > 52) {
      return [];
    }
    return primeDate({
      frequenza: v.frequenza,
      intervallo,
      dataInizio: v.dataInizio,
      dataFine: v.fine === 'Data' ? v.dataFine : null,
      numeroOccorrenze: v.fine === 'Numero' ? Number(v.numeroOccorrenze) || null : null,
    }).map(dataBreve);
  });

  readonly ripetizione = computed(() => {
    const v = this.valori();
    const intervallo = Number(v.intervallo);
    return v.dataInizio && v.frequenza && intervallo >= 1
      ? testoRipetizione({ frequenza: v.frequenza, intervallo, dataInizio: v.dataInizio })
      : '';
  });

  /** Categorie attive del tipo scelto, più quella già associata alla ricorrenza. */
  readonly categorieProposte = computed(() =>
    this.categorieTutte().filter(
      (c) => c.tipo === this.tipo() && (c.attiva || c.id === this.ricorrenza()?.categoriaId),
    ),
  );

  /** Fornitori attivi, più quello già indicato nella ricorrenza. */
  readonly fornitoriProposti = computed(() =>
    this.fornitoriTutti().filter((f) => f.attiva || f.id === this.ricorrenza()?.fornitoreId),
  );

  /** Utenze attive, più quella già collegata alla ricorrenza. */
  readonly utenzeProposte = computed(() =>
    this.utenze().filter((u) => u.attiva || u.id === this.ricorrenza()?.utenzaId),
  );

  /** Modalità attive, più quelle già associate alla ricorrenza. */
  readonly modalitaProposte = computed(() => {
    const r = this.ricorrenza();
    return this.modalitaTutte().filter(
      (x) => x.attiva || x.id === r?.modalitaPagamentoId || x.id === r?.modalitaDestinazioneId,
    );
  });

  constructor() {
    this.form.controls.tipo.valueChanges.subscribe((tipo) => {
      const categoria = this.categorieTutte().find((c) => c.id === this.form.controls.categoriaId.value);
      if (tipo === 'Giroconto' || (categoria && categoria.tipo !== tipo)) {
        this.form.controls.categoriaId.setValue(null);
      }
      if (tipo !== 'Giroconto') {
        this.form.controls.modalitaDestinazioneId.setValue(null);
      }
      if (tipo === 'Giroconto') {
        this.form.controls.fornitoreId.setValue(null);
      }
      if (tipo !== 'Uscita') {
        this.form.controls.utenzaId.setValue(null);
      }
    });
    // Collegata a un'utenza: categoria e fornitore li danno le bollette ("Utenze" e il fornitore dell'utenza).
    this.form.controls.utenzaId.valueChanges.subscribe((utenzaId) => {
      if (utenzaId != null) {
        this.form.patchValue({ categoriaId: null, fornitoreId: null });
      }
    });
  }

  ngOnInit(): void {
    const r = this.ricorrenza();
    if (r) {
      this.form.setValue({
        nome: r.nome,
        tipo: r.tipo,
        importo: scriviImporto(r.importo),
        categoriaId: r.categoriaId,
        modalitaPagamentoId: r.modalitaPagamentoId,
        modalitaDestinazioneId: r.modalitaDestinazioneId,
        fornitoreId: r.fornitoreId ?? null,
        utenzaId: r.utenzaId ?? null,
        descrizione: r.descrizione ?? '',
        frequenza: r.frequenza,
        intervallo: r.intervallo,
        dataInizio: r.dataInizio,
        fine: r.dataFine ? 'Data' : r.numeroOccorrenze ? 'Numero' : 'Nessuna',
        dataFine: r.dataFine,
        numeroOccorrenze: r.numeroOccorrenze,
      });
    } else {
      const attive = this.modalitaTutte().filter((x) => x.attiva);
      this.form.controls.modalitaPagamentoId.setValue(attive.find((x) => x.predefinita)?.id ?? null);
    }
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    const v = this.form.getRawValue();
    const giroconto = v.tipo === 'Giroconto';
    const collegata = v.tipo === 'Uscita' && v.utenzaId != null;
    const errore = this.verifica(v, giroconto, collegata);
    if (this.form.invalid || errore) {
      this.form.markAllAsTouched();
      this.errore.set(errore);
      return;
    }

    const richiesta: RicorrenzaRichiesta = {
      nome: v.nome!.trim(),
      tipo: v.tipo ?? 'Uscita',
      importo: leggiImporto(v.importo)!,
      categoriaId: giroconto || collegata ? null : v.categoriaId,
      modalitaPagamentoId: v.modalitaPagamentoId!,
      modalitaDestinazioneId: giroconto ? v.modalitaDestinazioneId : null,
      fornitoreId: giroconto || collegata ? null : v.fornitoreId,
      utenzaId: collegata ? v.utenzaId : null,
      descrizione: v.descrizione?.trim() || null,
      frequenza: v.frequenza ?? 'Mensile',
      intervallo: Number(v.intervallo),
      dataInizio: v.dataInizio!,
      dataFine: v.fine === 'Data' ? v.dataFine : null,
      numeroOccorrenze: v.fine === 'Numero' ? Number(v.numeroOccorrenze) : null,
    };
    const ricorrenza = this.ricorrenza();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvata = ricorrenza
        ? await this.servizio.modifica(ricorrenza.id, richiesta)
        : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvata, 'salvato');
    } catch (e) {
      this.errore.set(messaggioErrore(e));
    } finally {
      this.salvataggio.set(false);
    }
  }

  /** Controlli che dipendono da più campi; null se va tutto bene. */
  private verifica(v: ReturnType<typeof this.form.getRawValue>, giroconto: boolean, collegata: boolean): string | null {
    if (!v.nome?.trim()) {
      return 'Inserisci il nome.';
    }
    if (giroconto ? !v.modalitaDestinazioneId : !collegata && !v.categoriaId) {
      return giroconto ? 'Scegli la modalità di destinazione.' : 'Scegli la categoria.';
    }
    if (giroconto && v.modalitaDestinazioneId === v.modalitaPagamentoId) {
      return 'Origine e destinazione devono essere diverse.';
    }
    if (v.fine === 'Data' && (!v.dataFine || (v.dataInizio && v.dataFine < v.dataInizio))) {
      return 'Indica una data di fine uguale o successiva alla data di inizio.';
    }
    const numero = Number(v.numeroOccorrenze);
    if (v.fine === 'Numero' && (!Number.isInteger(numero) || numero < 1 || numero > 600)) {
      return 'Indica un numero di occorrenze da 1 a 600.';
    }
    return null;
  }
}
