import { DecimalPipe, NgTemplateOutlet } from '@angular/common';
import type { OnDestroy, OnInit } from '@angular/core';
import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import type { AbstractControl, ValidationErrors } from '@angular/forms';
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
  IonProgressBar,
  IonSelect,
  IonSelectOption,
  IonTextarea,
  IonTitle,
  IonToggle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { cameraOutline, documentAttachOutline, scanOutline } from 'ionicons/icons';

import { SIMBOLO_UNITA } from '../anagrafiche/utenze';
import { messaggioErrore } from '../core/errori';
import type { Bolletta, BollettaRichiesta, Utenza } from '../core/modelli';
import { leggiConsumo, leggiImportoConSegno, scriviImporto } from '../movimenti/importi';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';

import { BolletteService } from './bollette.service';
import type { NomeCampoLetto } from './lettura/estrai-dati-bolletta';
import type { EsitoLettura } from './lettura/lettura-bolletta.service';
import { LetturaBollettaService } from './lettura/lettura-bolletta.service';
import { costoUnitario } from './stato';

const importoValido = (controllo: AbstractControl): ValidationErrors | null =>
  leggiImportoConSegno(controllo.value) === null ? { importo: true } : null;

const quotaValida = (controllo: AbstractControl): ValidationErrors | null =>
  controllo.value && leggiImportoConSegno(controllo.value) === null ? { importo: true } : null;

const consumoValido = (controllo: AbstractControl): ValidationErrors | null =>
  controllo.value && leggiConsumo(controllo.value) === null ? { consumo: true } : null;

/**
 * Registrazione e modifica di una bolletta. Il consumo ha il suffisso dell'unità dell'utenza
 * e il costo unitario si aggiorna mentre si scrive. Chiude con ruolo 'salvata' e la bolletta salvata
 * (che può contenere avvisi, es. periodo sovrapposto).
 *
 * In creazione si può acquisire la bolletta da foto o PDF: il documento è letto sul dispositivo e
 * i dati trovati precompilano solo i campi ancora vuoti, evidenziati finché non vengono modificati.
 * Nulla è salvato finché l'utente non preme Salva.
 */
@Component({
  selector: 'app-bolletta-modale',
  templateUrl: 'bolletta-modale.component.html',
  styles: `
    .letto {
      --background: var(--ion-color-success-tint, #e8f5e9);
      --color: var(--ion-color-success-contrast-shade, #000);
    }
    .lettura-azioni {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
    }
    .solo-lettori {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
      white-space: nowrap;
    }
  `,
  imports: [
    DecimalPipe,
    NgTemplateOutlet,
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
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
    IonTextarea,
    IonNote,
    IonIcon,
    IonProgressBar,
    IonToggle,
  ],
})
export class BollettaModaleComponent implements OnInit, OnDestroy {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(BolletteService);
  protected readonly lettura = inject(LetturaBollettaService);

  /** Bolletta da modificare; assente in creazione. */
  readonly bolletta = input<Bolletta | null>(null);
  /** Utenze dell'abitazione (anche disattivate, per la bolletta in modifica). */
  readonly utenze = input<Utenza[]>([]);

  /** Valori inseriti dalla lettura del documento, per nome di campo: evidenziati finché non cambiano. */
  private readonly letti = signal<Record<string, unknown>>({});
  /** Quanti campi ha compilato l'ultima lettura. */
  readonly campiCompilati = signal(0);
  /** Avviso quando la fotocamera non ha prodotto alcun file (permesso negato o scatto annullato). */
  readonly avvisoFotocamera = signal<string | null>(null);

  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    utenzaId: [null as number | null, Validators.required],
    numeroDocumento: ['', Validators.maxLength(40)],
    dataEmissione: [null as string | null],
    periodoDal: ['', Validators.required],
    periodoAl: ['', Validators.required],
    consumo: ['', consumoValido],
    importo: ['', [Validators.required, importoValido]],
    conguaglio: [false],
    quotaConguaglio: ['', quotaValida],
    dataScadenza: ['', Validators.required],
    note: ['', Validators.maxLength(500)],
  });

  private readonly valori = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });

  /** Utenze attive, più quella già associata alla bolletta. */
  readonly utenzeProposte = computed(() => this.utenze().filter((u) => u.attiva || u.id === this.bolletta()?.utenzaId));

  readonly utenzaScelta = computed(() => this.utenze().find((u) => u.id === this.valori().utenzaId) ?? null);

  /** Simbolo dell'unità dell'utenza scelta; vuoto per le utenze a canone, che non hanno consumo. */
  readonly unita = computed(() => {
    const utenza = this.utenzaScelta();
    return utenza ? SIMBOLO_UNITA[utenza.unitaMisura] : '';
  });

  readonly costoUnitario = computed(() =>
    costoUnitario(leggiImportoConSegno(this.valori().importo), leggiConsumo(this.valori().consumo)),
  );

  /** Quota positiva non inferiore all'importo: il server la rifiuta, perché si sottrae dal movimento. */
  readonly quotaTroppoAlta = computed(() => {
    const { importo, quotaConguaglio } = this.valori();
    const i = leggiImportoConSegno(importo);
    const q = leggiImportoConSegno(quotaConguaglio);
    return this.conguaglio() && i !== null && i > 0 && q !== null && q > 0 && q >= i;
  });

  readonly aCredito = computed(() => (leggiImportoConSegno(this.valori().importo) ?? 0) < 0);

  /** Conguaglio scelto dall'utente, o imposto da un importo negativo (il toggle è allora bloccato). */
  readonly conguaglio = computed(() => this.aCredito() || !!this.valori().conguaglio);
  /** Scelta dell'utente prima che un importo negativo bloccasse il toggle. */
  private sceltaConguaglio = false;

  /** Messaggio sull'esito dell'ultima lettura, o null. */
  readonly esitoLettura = computed(() => {
    switch (this.lettura.stato()) {
      case 'ok': {
        const n = this.campiCompilati();
        return n === 0
          ? 'Ho letto il documento ma i campi erano già compilati: nulla è stato sostituito.'
          : `${n === 1 ? 'Letto 1 campo' : `Letti ${n} campi`}: controlla prima di salvare.`;
      }
      case 'vuoto':
        return 'Non ho trovato dati utili nel documento: compila il modulo a mano.';
      case 'errore':
        return this.lettura.messaggio();
      default:
        return this.avvisoFotocamera();
    }
  });

  readonly percentuale = computed(() => Math.round(this.lettura.avanzamento() * 100));

  constructor() {
    addIcons({ cameraOutline, documentAttachOutline, scanOutline });
    const { importo, conguaglio, quotaConguaglio } = this.form.controls;
    // Senza conguaglio la quota non si conserva (e il campo, nascosto, non deve bloccare il salvataggio).
    conguaglio.valueChanges.pipe(takeUntilDestroyed()).subscribe((attivo) => {
      if (!attivo) {
        quotaConguaglio.setValue('');
      }
    });
    importo.valueChanges.pipe(takeUntilDestroyed()).subscribe((testo) => {
      const negativo = (leggiImportoConSegno(testo) ?? 0) < 0;
      if (negativo && conguaglio.enabled) {
        this.sceltaConguaglio = !!conguaglio.value;
        conguaglio.setValue(true);
        conguaglio.disable();
      } else if (!negativo && conguaglio.disabled) {
        conguaglio.enable();
        conguaglio.setValue(this.sceltaConguaglio);
      }
    });
  }

  ngOnDestroy(): void {
    this.lettura.azzera();
  }

  /** Il campo è stato compilato dalla lettura e l'utente non l'ha ancora cambiato. */
  letto(campo: string): boolean {
    const inserito = this.letti()[campo];
    return inserito !== undefined && inserito === (this.valori() as Record<string, unknown>)[campo];
  }

  fotoAnnullata(): void {
    this.avvisoFotocamera.set(
      'Nessuna foto acquisita. Se la fotocamera non si apre controlla il permesso, oppure usa «Carica PDF».',
    );
  }

  async documentoScelto(evento: Event): Promise<void> {
    const input = evento.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    input.value = '';
    this.avvisoFotocamera.set(null);
    if (!file) {
      this.fotoAnnullata();
      return;
    }
    const esito = await this.lettura.leggi(file, this.utenze());
    if (esito) {
      this.applica(esito);
    }
  }

  annullaLettura(): void {
    this.lettura.annulla();
  }

  /** Compila solo i campi ancora vuoti: ciò che l'utente ha già inserito non si tocca. */
  private applica(esito: EsitoLettura): void {
    const vuoto = (valore: unknown): boolean => valore === null || valore === undefined || valore === '';
    const applicati: Record<string, unknown> = {};
    const c = this.form.controls;

    if (esito.utenza && vuoto(c.utenzaId.value) && this.utenzeProposte().some((u) => u.id === esito.utenza?.id)) {
      c.utenzaId.setValue(esito.utenza.id);
      applicati['utenzaId'] = esito.utenza.id;
    }

    const d = esito.dati;
    const proposte: Record<NomeCampoLetto, string | null> = {
      numeroDocumento: d.numeroDocumento?.valore ?? null,
      dataEmissione: d.dataEmissione?.valore ?? null,
      periodoDal: d.periodoDal?.valore ?? null,
      periodoAl: d.periodoAl?.valore ?? null,
      consumo: d.consumo ? String(d.consumo.valore).replace('.', ',') : null,
      importo: d.importo
        ? d.importo.valore < 0
          ? `-${scriviImporto(-d.importo.valore)}`
          : scriviImporto(d.importo.valore)
        : null,
      dataScadenza: d.dataScadenza?.valore ?? null,
    };
    for (const [nome, valore] of Object.entries(proposte) as [NomeCampoLetto, string | null][]) {
      if (valore !== null && vuoto(c[nome].value)) {
        c[nome].setValue(valore);
        applicati[nome] = valore;
      }
    }

    this.letti.update((prima) => ({ ...prima, ...applicati }));
    this.campiCompilati.set(Object.keys(applicati).length);
  }

  ngOnInit(): void {
    const b = this.bolletta();
    if (b) {
      this.form.setValue({
        utenzaId: b.utenzaId,
        numeroDocumento: b.numeroDocumento ?? '',
        dataEmissione: b.dataEmissione,
        periodoDal: b.periodoDal,
        periodoAl: b.periodoAl,
        consumo: b.consumo === null ? '' : String(b.consumo).replace('.', ','),
        importo: scriviImporto(b.importo),
        conguaglio: b.conguaglio ?? b.importo < 0,
        quotaConguaglio: b.quotaConguaglio == null ? '' : scriviImporto(b.quotaConguaglio),
        dataScadenza: b.dataScadenza,
        note: b.note ?? '',
      });
    } else {
      const attive = this.utenze().filter((u) => u.attiva);
      if (attive.length === 1) {
        this.form.controls.utenzaId.setValue(attive[0].id);
      }
    }
  }

  annulla(): Promise<boolean> {
    return this.modale.dismiss(null, 'cancel');
  }

  async salva(): Promise<void> {
    const v = this.form.getRawValue();
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.errore.set(v.utenzaId === null ? "Scegli l'utenza." : null);
      return;
    }
    if (this.quotaTroppoAlta()) {
      this.errore.set("La quota di conguaglio deve essere minore dell'importo.");
      return;
    }
    if (v.periodoAl! < v.periodoDal!) {
      this.errore.set("La fine del periodo non può precedere l'inizio.");
      return;
    }

    const richiesta: BollettaRichiesta = {
      utenzaId: v.utenzaId!,
      periodoDal: v.periodoDal!,
      periodoAl: v.periodoAl!,
      importo: leggiImportoConSegno(v.importo)!,
      dataScadenza: v.dataScadenza!,
      consumo: this.unita() ? leggiConsumo(v.consumo) : null,
      numeroDocumento: v.numeroDocumento?.trim() || null,
      dataEmissione: v.dataEmissione || null,
      note: v.note?.trim() || null,
      conguaglio: this.conguaglio(),
      quotaConguaglio: this.conguaglio() && v.quotaConguaglio ? leggiImportoConSegno(v.quotaConguaglio) : null,
    };
    const bolletta = this.bolletta();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvata = bolletta
        ? await this.servizio.modifica(bolletta.id, richiesta)
        : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvata, 'salvata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
