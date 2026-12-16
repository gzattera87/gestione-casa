import { CurrencyPipe } from '@angular/common';
import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import type { AbstractControl, ValidationErrors } from '@angular/forms';
import { FormBuilder, FormControl, FormRecord, ReactiveFormsModule, Validators } from '@angular/forms';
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
  ToastController,
} from '@ionic/angular';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type {
  Categoria,
  DivisioneSpesa,
  Fornitore,
  ImpostazioniRipartizione,
  ModalitaPagamento,
  Movimento,
  MovimentoRichiesta,
  TipoMovimento,
} from '../core/modelli';
import {
  type AnteprimaMovimento,
  CodaMovimentiService,
  type OperazioneInCoda,
  nuovaChiaveClient,
} from '../core/offline/coda-movimenti.service';
import { ConnettivitaService, erroreDiRete } from '../core/offline/connettivita.service';
import { SOLDI_COMUNI, centesimi, dividiResto, leggiQuota, propostaPagatore } from '../ripartizione/divisione';
import { LookupNuovoDirective, NUOVO, conAggiunte } from '../shared/lookup-nuovo/lookup-nuovo.directive';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';
import { SERVE_CONNESSIONE } from '../shared/serve-connessione';

import { leggiImporto, oggiIso, scriviImporto } from './importi';
import { MovimentiService } from './movimenti.service';

/** Persona a cui si può assegnare il pagamento o una quota. */
interface Persona {
  utenteId: number;
  nome: string;
}

const importoValido = (controllo: AbstractControl): ValidationErrors | null =>
  leggiImporto(controllo.value) === null ? { importo: true } : null;

export const MESSAGGIO_IN_CODA = 'Salvato sul dispositivo, verrà inviato appena possibile';

/**
 * Inserimento rapido e modifica di un movimento. In creazione propone tipo Uscita,
 * data di oggi e modalità predefinita, con il focus sull'importo. Chiude con ruolo 'salvato'
 * o, se il movimento resta sul dispositivo (offline o rete caduta), con ruolo 'inCoda'.
 */
@Component({
  selector: 'app-movimento-modale',
  templateUrl: 'movimento-modale.component.html',
  imports: [
    LookupNuovoDirective,
    CurrencyPipe,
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
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
    IonNote,
  ],
})
export class MovimentoModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(MovimentiService);
  private readonly coda = inject(CodaMovimentiService);
  private readonly connettivita = inject(ConnettivitaService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly toast = inject(ToastController);

  /** Movimento da modificare; assente in creazione. */
  readonly movimento = input<Movimento | null>(null);
  /** Movimento ancora da sincronizzare da correggere sul dispositivo. */
  readonly inCoda = input<OperazioneInCoda | null>(null);

  /**
   * Identifica questo inserimento: stabile tra i tentativi (doppio tocco, rete caduta, coda),
   * così il server non lo registra due volte.
   */
  private chiaveClient = '';
  readonly categorie = input<Categoria[]>([]);
  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly categorieNuove = signal<Categoria[]>([]);
  readonly categorieTutte = computed(() => conAggiunte(this.categorie(), this.categorieNuove()));
  readonly modalita = input<ModalitaPagamento[]>([]);
  /** Voci create in linea dal campo «+ Nuovo…». */
  readonly modalitaNuove = signal<ModalitaPagamento[]>([]);
  readonly modalitaTutte = computed(() => conAggiunte(this.modalita(), this.modalitaNuove()));
  /** Fornitori dell'abitazione, anche disattivati (per mostrare quello già indicato). */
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
  /** Impostazioni della ripartizione dell'abitazione; null o disattivata = niente "Pagato da" e "Dividi". */
  readonly ripartizione = input<ImpostazioniRipartizione | null>(null);

  private readonly campoImporto = viewChild<IonInput>('importo');

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  /** Il saldo di una voce dare/avere si vede soltanto: si gestisce dalla sezione Dare/Avere. */
  readonly solaLettura = computed(() => !!this.movimento()?.daDareAvere);

  readonly form = inject(FormBuilder).group({
    tipo: ['Uscita' as TipoMovimento, Validators.required],
    importo: ['', [Validators.required, importoValido]],
    data: [oggiIso(), Validators.required],
    categoriaId: [null as number | null],
    modalitaPagamentoId: [null as number | null, Validators.required],
    modalitaDestinazioneId: [null as number | null],
    fornitoreId: [null as number | null],
    descrizione: ['', Validators.maxLength(200)],
    /** Utente che ha pagato, o {@link SOLDI_COMUNI}. */
    pagatoDa: [SOLDI_COMUNI],
    divisione: ['Quote' as DivisioneSpesa],
  });

  /** Importi della divisione personalizzata, per utenteId. */
  readonly quote = new FormRecord<FormControl<string>>({});

  private readonly tipoForm = toSignal(this.form.controls.tipo.valueChanges, {
    initialValue: 'Uscita' as TipoMovimento,
  });
  readonly tipo = computed(() => this.tipoForm() ?? 'Uscita');
  readonly giroconto = computed(() => this.tipo() === 'Giroconto');

  // Ripartizione delle spese.
  private readonly valori = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });
  private readonly valoriQuote = toSignal(this.quote.valueChanges, { initialValue: {} as Record<string, string> });

  /** "Pagato da" e "Dividi" solo per le uscite, con la ripartizione attiva. */
  readonly ripartizioneVisibile = computed(() => !!this.ripartizione()?.attiva && this.tipo() === 'Uscita');

  /** Membri attuali, più chi compare già nel movimento (es. un ex membro pagatore o con una quota). */
  readonly persone = computed<Persona[]>(() => {
    const persone = new Map<number, string>((this.ripartizione()?.quote ?? []).map((q) => [q.utenteId, q.nome]));
    const m = this.movimento();
    if (m?.pagatoDaUtenteId != null && m.pagatoDaNome) {
      persone.set(m.pagatoDaUtenteId, persone.get(m.pagatoDaUtenteId) ?? m.pagatoDaNome);
    }
    for (const q of m?.quote ?? []) {
      persone.set(q.utenteId, persone.get(q.utenteId) ?? q.nome);
    }
    return [...persone].map(([utenteId, nome]) => ({ utenteId, nome }));
  });

  readonly soldiComuni = SOLDI_COMUNI;
  readonly conPagatore = computed(() => this.valori().pagatoDa !== SOLDI_COMUNI);
  readonly personalizzata = computed(() => this.valori().divisione === 'Personalizzata');

  /** Centesimi ancora da assegnare nella divisione personalizzata (null se una quota non è valida). */
  readonly residuo = computed<number | null>(() => {
    const importo = leggiImporto(this.valori().importo) ?? 0;
    this.valoriQuote();
    const assegnato = this.importiQuote();
    return assegnato === null ? null : centesimi(importo) - assegnato.reduce((s, q) => s + centesimi(q), 0);
  });

  /** L'uscita è precedente alla data di inizio: non entra nei conti tra i membri. */
  readonly primaDellInizio = computed(() => {
    const dal = this.ripartizione()?.dal;
    const data = this.valori().data;
    return !!dal && !!data && data < dal;
  });

  /** Il salvataggio è bloccato finché la divisione personalizzata non assegna tutto l'importo. */
  readonly divisioneIncompleta = computed(
    () => this.ripartizioneVisibile() && this.conPagatore() && this.personalizzata() && this.residuo() !== 0,
  );

  /** Categorie attive del tipo scelto, più quella già associata al movimento (anche se disattivata). */
  readonly categorieProposte = computed(() =>
    this.categorieTutte().filter((c) => c.tipo === this.tipo() && (c.attiva || c.id === this.movimento()?.categoriaId)),
  );

  /**
   * Modalità attive, più quelle già associate al movimento. Per un'entrata solo quelle su cui
   * sarebbe mia o condivisa (più quella dell'entrata che si sta modificando).
   */
  readonly modalitaProposte = computed(() => {
    const m = this.movimento();
    const entrata = this.tipo() === 'Entrata';
    return this.modalitaTutte().filter(
      (x) =>
        (x.attiva || x.id === m?.modalitaPagamentoId || x.id === m?.modalitaDestinazioneId) &&
        (!entrata || this.ammessa(x, 'Entrata')),
    );
  });

  /** Fornitori attivi, più quello già indicato nel movimento (anche se disattivato). */
  readonly fornitoriProposti = computed(() => {
    const giaIndicato = this.movimento()?.fornitoreId ?? this.inCoda()?.richiesta.fornitoreId;
    return this.fornitoriTutti().filter((f) => f.attiva || f.id === giaIndicato);
  });

  /** L'utente ha scelto la modalità a mano: la categoria non la cambia più. */
  private modalitaToccata = false;
  /** L'utente ha scelto il fornitore a mano: la categoria non lo cambia più. */
  private fornitoreToccato = false;
  /** L'utente ha scelto il pagatore a mano: la modalità non lo cambia più. */
  private pagatoreToccato = false;

  constructor() {
    // Nel nuovo movimento la modalità propone il pagatore (il suo titolare).
    this.form.controls.modalitaPagamentoId.valueChanges.subscribe((modalitaId) => {
      if (!this.movimento() && !this.pagatoreToccato) {
        this.form.controls.pagatoDa.setValue(this.pagatoreProposto(modalitaId));
      }
    });
    // Nel nuovo movimento la categoria propone la sua modalità abituale (o la predefinita)
    // e il suo fornitore abituale (o nessuno), salvo scelte fatte a mano.
    this.form.controls.categoriaId.valueChanges.subscribe((categoriaId) => {
      if (this.movimento()) {
        return;
      }
      if (!this.modalitaToccata) {
        this.form.controls.modalitaPagamentoId.setValue(this.modalitaProposta(categoriaId));
      }
      if (!this.fornitoreToccato) {
        this.form.controls.fornitoreId.setValue(this.fornitoreProposto(categoriaId));
      }
    });
    this.form.controls.tipo.valueChanges.subscribe((tipo) => {
      const categoria = this.categorieTutte().find((c) => c.id === this.form.controls.categoriaId.value);
      if (tipo === 'Giroconto' || (categoria && categoria.tipo !== tipo)) {
        this.form.controls.categoriaId.setValue(null);
      }
      if (tipo === 'Giroconto') {
        // Un giroconto non ha fornitore: il campo è nascosto e si svuota.
        this.form.controls.fornitoreId.setValue(null);
      } else {
        this.form.controls.modalitaDestinazioneId.setValue(null);
      }
      const scelta = this.modalitaTutte().find((x) => x.id === this.form.controls.modalitaPagamentoId.value);
      if (scelta && !this.ammessa(scelta, tipo)) {
        this.form.controls.modalitaPagamentoId.setValue(null);
      }
    });
  }

  ngOnInit(): void {
    const m = this.movimento();
    const q = this.inCoda();
    this.chiaveClient = q?.chiaveClient ?? nuovaChiaveClient();
    if (q) {
      // Le scelte fatte all'inserimento restano: nessuna nuova proposta da categoria o modalità.
      const r = q.richiesta;
      this.modalitaToccata = true;
      this.fornitoreToccato = true;
      this.pagatoreToccato = !!r.pagatoDa;
      this.form.setValue({
        tipo: r.tipo,
        importo: scriviImporto(r.importo),
        data: r.data,
        categoriaId: r.categoriaId,
        modalitaPagamentoId: r.modalitaPagamentoId,
        modalitaDestinazioneId: r.modalitaDestinazioneId,
        fornitoreId: r.fornitoreId ?? null,
        descrizione: r.descrizione ?? '',
        pagatoDa: r.pagatoDa ? (r.pagatoDa.utenteId ?? SOLDI_COMUNI) : this.pagatoreProposto(r.modalitaPagamentoId),
        divisione: r.divisione ?? 'Quote',
      });
    } else if (m) {
      this.form.setValue({
        tipo: m.tipo,
        importo: scriviImporto(m.importo),
        data: m.data,
        categoriaId: m.categoriaId,
        modalitaPagamentoId: m.modalitaPagamentoId,
        modalitaDestinazioneId: m.modalitaDestinazioneId,
        fornitoreId: m.fornitoreId ?? null,
        descrizione: m.descrizione ?? '',
        // Un'uscita salvata senza divisione è fuori dai conti: pagatore conservato (se c'è) o soldi comuni.
        pagatoDa: m.pagatoDaUtenteId ?? (m.divisione ? SOLDI_COMUNI : this.pagatoreProposto(m.modalitaPagamentoId)),
        divisione: m.divisione ?? 'Quote',
      });
    } else {
      this.form.controls.modalitaPagamentoId.setValue(this.modalitaProposta(null));
    }

    const salvate = new Map((m?.quote ?? q?.richiesta.quote ?? []).map((x) => [x.utenteId, x.importo]));
    const personalizzata = (m?.divisione ?? q?.richiesta.divisione) === 'Personalizzata';
    for (const p of this.persone()) {
      const importo = personalizzata ? salvate.get(p.utenteId) : undefined;
      this.quote.addControl(
        String(p.utenteId),
        new FormControl(importo ? scriviImporto(importo) : '', { nonNullable: true }),
      );
    }

    if (this.solaLettura()) {
      this.form.disable();
      this.quote.disable();
    }
  }

  /** Scelta della modalità dall'utente (ionChange non scatta per i valori impostati dal codice). */
  modalitaScelta(): void {
    this.modalitaToccata = true;
  }

  /** Scelta del fornitore dall'utente: prevale sulla proposta della categoria. */
  fornitoreScelto(): void {
    this.fornitoreToccato = true;
  }

  /** Scelta del pagatore dall'utente: prevale sulla proposta della modalità. */
  pagatoreScelto(): void {
    this.pagatoreToccato = true;
  }

  /** Assegna in parti uguali quanto resta da dividere, a chi non ha ancora una quota (o a tutti). */
  dividiIlResto(): void {
    const residuo = this.residuo();
    const importi = this.importiQuote();
    if (residuo === null || importi === null || residuo <= 0) {
      return;
    }
    const nuove = dividiResto(importi, residuo);
    this.persone().forEach((p, i) => this.quote.controls[String(p.utenteId)]?.setValue(scriviImporto(nuove[i])));
  }

  /** Quote personalizzate nell'ordine di {@link persone}; null se una non è un importo valido. */
  private importiQuote(): number[] | null {
    const importi = this.persone().map((p) => leggiQuota(this.quote.controls[String(p.utenteId)]?.value));
    return importi.some((q) => q === null) ? null : (importi as number[]);
  }

  private pagatoreProposto(modalitaId: number | null): number {
    const membri = (this.ripartizione()?.quote ?? []).map((q) => q.utenteId);
    return propostaPagatore(
      this.modalitaTutte().find((x) => x.id === modalitaId),
      membri,
    );
  }

  /**
   * Modalità abituale della categoria se attiva, altrimenti la predefinita dell'abitazione;
   * nessuna se non è utilizzabile per il tipo scelto.
   */
  private modalitaProposta(categoriaId: number | null): number | null {
    const abituale = this.categorieTutte().find((c) => c.id === categoriaId)?.modalitaPagamentoId;
    const attive = this.modalitaTutte().filter((x) => x.attiva);
    const proposta = attive.find((x) => x.id === abituale) ?? attive.find((x) => x.predefinita);
    return proposta && this.ammessa(proposta, this.form.controls.tipo.value) ? proposta.id : null;
  }

  /**
   * Un'entrata non va su una modalità di un altro membro, salvo che sia quella dell'entrata in
   * modifica. Senza il flag (dati salvati sul dispositivo prima dell'aggiornamento) decide il server.
   */
  private ammessa(modalita: ModalitaPagamento, tipo: TipoMovimento | null): boolean {
    const m = this.movimento();
    return (
      tipo !== 'Entrata' ||
      modalita.utilizzabilePerEntrate !== false ||
      (m?.tipo === 'Entrata' && m.modalitaPagamentoId === modalita.id)
    );
  }

  /** Fornitore abituale della categoria se attivo, altrimenti nessuno. */
  private fornitoreProposto(categoriaId: number | null): number | null {
    const abituale = this.categorieTutte().find((c) => c.id === categoriaId)?.fornitoreId;
    return this.fornitoriTutti().find((f) => f.id === abituale && f.attiva)?.id ?? null;
  }

  /** Lifecycle Ionic: la modale è visibile, il focus va sull'importo. */
  ionViewDidEnter(): void {
    void this.campoImporto()?.setFocus();
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    if (this.solaLettura()) {
      return;
    }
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
    if (this.divisioneIncompleta()) {
      const residuo = this.residuo();
      this.errore.set(
        residuo === null
          ? 'Controlla le quote: ogni importo deve essere positivo, al centesimo.'
          : 'Assegna tutto l’importo prima di salvare.',
      );
      return;
    }

    const richiesta: MovimentoRichiesta = {
      tipo: v.tipo ?? 'Uscita',
      data: v.data ?? oggiIso(),
      importo: leggiImporto(v.importo)!,
      categoriaId: giroconto ? null : v.categoriaId,
      modalitaPagamentoId: v.modalitaPagamentoId!,
      modalitaDestinazioneId: giroconto ? v.modalitaDestinazioneId : null,
      fornitoreId: giroconto ? null : v.fornitoreId,
      descrizione: v.descrizione?.trim() || null,
      ...this.datiRipartizione(),
    };
    const movimento = this.movimento();
    const inCoda = this.inCoda();

    // Modificare un movimento già sul server richiede il server.
    if (movimento && !navigator.onLine) {
      this.errore.set(SERVE_CONNESSIONE);
      return;
    }

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      if (inCoda) {
        const aggiornata = await this.coda.aggiorna(inCoda.chiaveClient, richiesta, this.anteprima(richiesta, inCoda));
        await this.modale.dismiss(aggiornata, 'inCoda');
      } else if (movimento) {
        await this.modale.dismiss(await this.servizio.modifica(movimento.id, richiesta), 'salvato');
      } else {
        await this.crea({ ...richiesta, chiaveClient: this.chiaveClient });
      }
    } catch (errore) {
      // Errori del dispositivo (coda) col loro messaggio; HttpErrorResponse non è un Error.
      this.errore.set(errore instanceof Error ? errore.message : messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }

  /**
   * Nuovo movimento: offline va direttamente in coda; online si invia e, se la rete cade
   * (errore di rete o timeout), va in coda con la stessa chiave invece di mostrare un errore.
   */
  private async crea(richiesta: MovimentoRichiesta & { chiaveClient: string }): Promise<void> {
    if (navigator.onLine) {
      try {
        await this.modale.dismiss(await this.servizio.crea(richiesta), 'salvato');
        return;
      } catch (errore) {
        if (!erroreDiRete(errore)) {
          throw errore;
        }
        this.connettivita.segnalaErroreRete();
      }
    }
    const abitazioneId = this.abitazioneCorrente.abitazioneId();
    if (abitazioneId === null) {
      throw new Error('Nessuna abitazione corrente.');
    }
    const operazione = await this.coda.accoda(abitazioneId, richiesta, this.anteprima(richiesta));
    const avviso = await this.toast.create({ message: MESSAGGIO_IN_CODA, duration: 3000, position: 'bottom' });
    await avviso.present();
    await this.modale.dismiss(operazione, 'inCoda');
  }

  /** Nomi per l'elenco offline; l'abitazione resta quella in cui il movimento è stato inserito. */
  private anteprima(richiesta: MovimentoRichiesta, inCoda?: OperazioneInCoda): AnteprimaMovimento {
    const nome = (id: number | null) => this.modalitaTutte().find((x) => x.id === id)?.nome ?? null;
    return {
      categoriaNome: this.categorieTutte().find((c) => c.id === richiesta.categoriaId)?.nome ?? null,
      modalitaNome: nome(richiesta.modalitaPagamentoId) ?? '',
      modalitaDestinazioneNome: nome(richiesta.modalitaDestinazioneId),
      fornitoreNome: this.fornitoriTutti().find((f) => f.id === richiesta.fornitoreId)?.nome ?? null,
      abitazioneNome: inCoda?.anteprima.abitazioneNome ?? this.abitazioneCorrente.abitazione()?.nome ?? '',
    };
  }

  /** Pagatore e divisione da inviare; nulla se la ripartizione non si applica (il server decide). */
  private datiRipartizione(): Pick<MovimentoRichiesta, 'pagatoDa' | 'divisione' | 'quote'> {
    if (!this.ripartizioneVisibile()) {
      return {};
    }
    const { pagatoDa, divisione } = this.form.getRawValue();
    if (pagatoDa === SOLDI_COMUNI || pagatoDa === null) {
      return { pagatoDa: { utenteId: null } };
    }
    const scelta = divisione ?? 'Quote';
    return {
      pagatoDa: { utenteId: pagatoDa },
      divisione: scelta,
      ...(scelta === 'Personalizzata'
        ? {
            quote: this.persone().map((p, i) => ({ utenteId: p.utenteId, importo: this.importiQuote()![i] })),
          }
        : {}),
    };
  }
}
