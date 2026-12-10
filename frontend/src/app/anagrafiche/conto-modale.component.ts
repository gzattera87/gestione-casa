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

import { AbitazioniService } from '../abitazioni/abitazioni.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { Conto, ContoRichiesta, Membro } from '../core/modelli';

import { ContiService } from './conti.service';
import { ETICHETTE_TIPO_MODALITA, NOMI_ICONE, registraIconeAnagrafiche } from './icone';

/** Lunghezze massime del server (Conto.LunghezzaNome, Conto.LunghezzaIstituto). */
export const LUNGHEZZA_NOME_CONTO = 60;
export const LUNGHEZZA_ISTITUTO_CONTO = 80;

/** Icona dei conti senza icona scelta. */
export const ICONA_CONTO = 'business';

interface Opzione {
  id: number;
  nome: string;
}

/**
 * Modale di creazione (senza `conto`) o modifica di un conto. Gli intestatari si scelgono tra i membri
 * (senza «+ Nuovo…»); in modifica restano proponibili gli intestatari che non sono più membri.
 * Le modalità collegate sono mostrate in sola lettura: il collegamento si fa dalla modalità.
 * Chiude con ruolo 'salvato'.
 */
@Component({
  selector: 'app-conto-modale',
  templateUrl: 'conto-modale.component.html',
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
export class ContoModaleComponent implements OnInit {
  private readonly modale = inject(ModalController);
  private readonly servizio = inject(ContiService);
  private readonly abitazioni = inject(AbitazioniService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);

  /** Conto da modificare; assente in creazione. */
  readonly conto = input<Conto | null>(null);

  readonly lunghezzaNome = LUNGHEZZA_NOME_CONTO;
  readonly lunghezzaIstituto = LUNGHEZZA_ISTITUTO_CONTO;
  readonly iconaPredefinita = ICONA_CONTO;
  readonly icone = NOMI_ICONE;
  readonly etichetteTipo = ETICHETTE_TIPO_MODALITA;
  readonly salvataggio = signal(false);
  readonly errore = signal<string | null>(null);
  readonly membri = signal<Membro[]>([]);

  readonly form = inject(FormBuilder).group({
    nome: ['', [Validators.required, Validators.maxLength(LUNGHEZZA_NOME_CONTO), Validators.pattern(/\S/)]],
    istituto: ['', Validators.maxLength(LUNGHEZZA_ISTITUTO_CONTO)],
    intestatariUtenteIds: [[] as number[]],
    saldoIniziale: [0 as number | null, [Validators.min(-9_999_999_999.99), Validators.max(9_999_999_999.99)]],
    dataSaldoIniziale: [null as string | null],
    icona: [null as string | null],
    attivo: [true],
  });

  /** Membri attuali più, in modifica, gli intestatari che non sono più membri (ex membri). */
  readonly intestatariProponibili = computed<Opzione[]>(() => {
    const opzioni: Opzione[] = this.membri().map((m) => ({
      id: m.utenteId,
      nome: `${m.nome ?? m.email}${m.sonoIo ? ' (io)' : ''}`,
    }));
    for (const i of this.conto()?.intestatari ?? []) {
      if (!opzioni.some((o) => o.id === i.utenteId)) {
        opzioni.push({ id: i.utenteId, nome: `${i.nome} (ex membro)` });
      }
    }
    return opzioni;
  });

  readonly modalitaCollegate = computed(() => this.conto()?.modalita ?? []);

  constructor() {
    registraIconeAnagrafiche();
  }

  ngOnInit(): void {
    const c = this.conto();
    if (c) {
      this.form.setValue({
        nome: c.nome,
        istituto: c.istituto ?? '',
        intestatariUtenteIds: c.intestatari.map((i) => i.utenteId),
        saldoIniziale: c.saldoIniziale,
        dataSaldoIniziale: c.dataSaldoIniziale,
        icona: c.icona,
        attivo: c.attivo,
      });
    }
    void this.caricaMembri();
  }

  private async caricaMembri(): Promise<void> {
    const abitazioneId = this.abitazioneCorrente.abitazioneId();
    if (abitazioneId === null) {
      return;
    }
    try {
      this.membri.set(await this.abitazioni.membri(abitazioneId));
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    }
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
    const istituto = (v.istituto ?? '').trim();
    const richiesta: ContoRichiesta = {
      nome: (v.nome ?? '').trim(),
      istituto: istituto || null,
      intestatariUtenteIds: v.intestatariUtenteIds ?? [],
      saldoIniziale: Number(v.saldoIniziale ?? 0),
      dataSaldoIniziale: v.dataSaldoIniziale || null,
      icona: v.icona,
      attivo: this.conto() ? v.attivo : null,
    };
    const conto = this.conto();

    this.salvataggio.set(true);
    this.errore.set(null);
    try {
      const salvato = conto ? await this.servizio.modifica(conto.id, richiesta) : await this.servizio.crea(richiesta);
      await this.modale.dismiss(salvato, 'salvato');
    } catch (errore) {
      this.errore.set(messaggioErrore(errore));
    } finally {
      this.salvataggio.set(false);
    }
  }
}
