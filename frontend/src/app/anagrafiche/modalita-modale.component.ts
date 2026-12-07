import type { OnInit } from '@angular/core';
import { Component, computed, inject, input, signal } from '@angular/core';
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
  IonSelect,
  IonSelectOption,
  IonTitle,
  IonToggle,
  IonToolbar,
  ModalController,
} from '@ionic/angular';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { ModalitaPagamento, ModalitaPagamentoRichiesta, TipoModalita } from '../core/modelli';

import { ETICHETTE_TIPO_MODALITA, ICONA_TIPO_MODALITA, NOMI_ICONE, registraIconeAnagrafiche } from './icone';
import { ModalitaPagamentoService } from './modalita-pagamento.service';

interface Opzione {
  id: number;
  nome: string;
}

/** Modale di creazione (senza `modalita`) o modifica di una modalità di pagamento. Chiude con ruolo 'salvata'. */
@Component({
  selector: 'app-modalita-modale',
  templateUrl: 'modalita-modale.component.html',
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
    IonSelect,
    IonSelectOption,
    IonToggle,
    IonIcon,
    IonNote,
  ],
})
export class ModalitaModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(ModalitaPagamentoService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);

  /** Modalità da modificare; assente in creazione. */
  readonly modalita = input<ModalitaPagamento | null>(null);
  /** Modalità esistenti dell'abitazione, per scegliere il conto di addebito di una carta. */
  readonly tutte = input<ModalitaPagamento[]>([]);

  readonly tipi = Object.entries(ETICHETTE_TIPO_MODALITA) as [TipoModalita, string][];
  readonly icone = NOMI_ICONE;
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);
  readonly tipoCorrente = signal<TipoModalita>('Conto');

  readonly form = inject(FormBuilder).group({
    nome: ['', [Validators.required, Validators.maxLength(60), Validators.pattern(/\S/)]],
    tipo: ['Conto' as TipoModalita, Validators.required],
    titolareUtenteId: [null as number | null],
    contoAddebitoId: [null as number | null],
    saldoIniziale: [0 as number | null, [Validators.min(-9_999_999_999.99), Validators.max(9_999_999_999.99)]],
    dataSaldoIniziale: [null as string | null],
    icona: [null as string | null],
    attiva: [true],
  });

  /** Conti attivi su cui può essere addebitata una carta (esclusa la modalità stessa). */
  readonly conti = computed<Opzione[]>(() =>
    this.tutte().filter((m) => m.tipo === 'Conto' && m.attiva && m.id !== this.modalita()?.id),
  );

  /**
   * Titolari proponibili: l'utente corrente e, in modifica, il titolare attuale.
   * L'elenco completo dei membri arriverà con la gestione della condivisione.
   */
  readonly titolari = computed<Opzione[]>(() => {
    const opzioni: Opzione[] = [];
    const me = this.abitazioneCorrente.me();
    if (me) {
      opzioni.push({ id: me.id, nome: `${me.nomeVisualizzato ?? me.email} (io)` });
    }
    const attuale = this.modalita();
    if (attuale?.titolareUtenteId && attuale.titolareUtenteId !== me?.id) {
      opzioni.push({ id: attuale.titolareUtenteId, nome: attuale.titolareNome ?? 'Titolare attuale' });
    }
    return opzioni;
  });

  constructor() {
    registraIconeAnagrafiche();
    this.form.controls.tipo.valueChanges.subscribe((tipo) => {
      this.tipoCorrente.set(tipo ?? 'Conto');
      if (tipo !== 'Carta') {
        this.form.controls.contoAddebitoId.setValue(null);
      }
    });
  }

  ngOnInit(): void {
    const m = this.modalita();
    if (m) {
      this.form.setValue({
        nome: m.nome,
        tipo: m.tipo,
        titolareUtenteId: m.titolareUtenteId,
        contoAddebitoId: m.contoAddebitoId,
        saldoIniziale: m.saldoIniziale,
        dataSaldoIniziale: m.dataSaldoIniziale,
        icona: m.icona,
        attiva: m.attiva,
      });
    }
  }

  iconaPredefinita(): string {
    return ICONA_TIPO_MODALITA[this.tipoCorrente()];
  }

  scegliIcona(icona: string): void {
    this.form.controls.icona.setValue(this.form.controls.icona.value === icona ? null : icona);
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
    const richiesta: ModalitaPagamentoRichiesta = {
      nome: (v.nome ?? '').trim(),
      tipo: v.tipo ?? 'Conto',
      titolareUtenteId: v.titolareUtenteId,
      contoAddebitoId: v.tipo === 'Carta' ? v.contoAddebitoId : null,
      saldoIniziale: Number(v.saldoIniziale ?? 0),
      dataSaldoIniziale: v.dataSaldoIniziale || null,
      icona: v.icona,
      attiva: this.modalita() ? v.attiva : null,
    };
    const modalita = this.modalita();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvata = modalita
        ? await this.servizio.modifica(modalita.id, richiesta)
        : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvata, 'salvata');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
