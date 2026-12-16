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
import type { Conto, ModalitaPagamento, ModalitaPagamentoRichiesta, TipoModalita } from '../core/modelli';
import { LookupNuovoDirective, NUOVO } from '../shared/lookup-nuovo/lookup-nuovo.directive';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';

import { ContiService } from './conti.service';
import { ETICHETTE_TIPO_MODALITA, ICONA_TIPO_MODALITA, NOMI_ICONE, registraIconeAnagrafiche } from './icone';
import { ModalitaPagamentoService } from './modalita-pagamento.service';

interface Opzione {
  id: number;
  nome: string;
}

/** Conto proponibile nel campo Conto. */
type OpzioneConto = Opzione & Pick<Conto, 'attivo'>;

/** Modale di creazione (senza `modalita`) o modifica di una modalità di pagamento. Chiude con ruolo 'salvata'. */
@Component({
  selector: 'app-modalita-modale',
  templateUrl: 'modalita-modale.component.html',
  styleUrls: ['anagrafica-modale.scss'],
  imports: [
    ReactiveFormsModule,
    LookupNuovoDirective,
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
    IonToggle,
    IonIcon,
    IonNote,
  ],
})
export class ModalitaModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(ModalitaPagamentoService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly contiService = inject(ContiService);

  /** Modalità da modificare; assente in creazione. */
  readonly modalita = input<ModalitaPagamento | null>(null);

  readonly tipi = Object.entries(ETICHETTE_TIPO_MODALITA) as [TipoModalita, string][];
  readonly icone = NOMI_ICONE;
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);
  readonly tipoCorrente = signal<TipoModalita>('Conto');
  readonly nuovo = NUOVO;
  /** Conti dell'abitazione (anche disattivati) e quelli creati in linea con «+ Nuovo…». */
  readonly conti = signal<OpzioneConto[]>([]);

  readonly form = inject(FormBuilder).group({
    nome: ['', [Validators.required, Validators.maxLength(60), Validators.pattern(/\S/)]],
    tipo: ['Conto' as TipoModalita, Validators.required],
    titolareUtenteId: [null as number | null],
    contoId: [null as number | null],
    icona: [null as string | null],
    attiva: [true],
  });

  /** Conti proponibili, per qualunque tipo: quelli attivi più quello già collegato anche se disattivato. */
  readonly contiProposti = computed<Opzione[]>(() =>
    this.conti().filter((c) => c.attivo || c.id === this.modalita()?.contoId),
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
    this.form.controls.tipo.valueChanges.subscribe((tipo) => this.tipoCorrente.set(tipo ?? 'Conto'));
  }

  ngOnInit(): void {
    const m = this.modalita();
    if (m) {
      this.form.setValue({
        nome: m.nome,
        tipo: m.tipo,
        titolareUtenteId: m.titolareUtenteId,
        contoId: m.contoId,
        icona: m.icona,
        attiva: m.attiva,
      });
    }
    void this.caricaConti();
  }

  /** Conti dalla cache se offline; senza dati il campo propone solo il conto già collegato. */
  private async caricaConti(): Promise<void> {
    let conti: OpzioneConto[] = [];
    try {
      conti = await this.contiService.elenco({ includiInattivi: true });
    } catch {
      const m = this.modalita();
      if (m?.contoId != null && m.contoNome) {
        conti = [{ id: m.contoId, nome: m.contoNome, attivo: true }];
      }
    }
    this.conti.update((creati) => [...conti, ...creati.filter((c) => !conti.some((x) => x.id === c.id))]);
  }

  /** Conto creato in linea con «+ Nuovo…»: si aggiunge alle scelte (la direttiva lo seleziona). */
  contoCreato(conto: Conto): void {
    this.conti.update((l) => [...l, { id: conto.id, nome: conto.nome, attivo: conto.attivo }]);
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
      contoId: v.contoId,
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
