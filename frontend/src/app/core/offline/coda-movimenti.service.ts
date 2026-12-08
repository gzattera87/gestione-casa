import { Injectable, computed, inject, signal } from '@angular/core';

import type { MovimentoRichiesta } from '../modelli';

import { ArchivioUtenteService, STORE_CODA } from './archivio-locale';

export type StatoOperazione = 'InAttesa' | 'InInvio' | 'DaCorreggere';

/** Nomi da mostrare offline nell'elenco, senza rileggere le anagrafiche. */
export interface AnteprimaMovimento {
  categoriaNome: string | null;
  modalitaNome: string;
  modalitaDestinazioneNome: string | null;
  /** Assente nelle operazioni accodate prima dell'introduzione dei fornitori. */
  fornitoreNome?: string | null;
  /** Abitazione in cui è stato inserito (per i messaggi, anche se non se ne è più membri). */
  abitazioneNome: string;
}

/** Rifiuto del server che un nuovo tentativo non risolve. */
export interface ErroreOperazione {
  status: number;
  messaggio: string;
  campi?: Record<string, string>;
}

/** Movimento creato sul dispositivo e non ancora registrato dal server (design D4). */
export interface OperazioneInCoda {
  /** Uguale a `richiesta.chiaveClient`: il server non registra due volte la stessa chiave. */
  chiaveClient: string;
  abitazioneId: number;
  tipo: 'creaMovimento';
  richiesta: MovimentoRichiesta & { chiaveClient: string };
  anteprima: AnteprimaMovimento;
  stato: StatoOperazione;
  errore?: ErroreOperazione;
  tentativi: number;
  prossimoTentativoIl?: string;
  creatoIl: string;
}

/** UUID v4 per `chiaveClient`; `randomUUID` esiste solo nei contesti sicuri (non su http in LAN). */
export function nuovaChiaveClient(): string {
  if (typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  const b = crypto.getRandomValues(new Uint8Array(16));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  const h = [...b].map((x) => x.toString(16).padStart(2, '0')).join('');
  return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20)}`;
}

/** Senza IndexedDB (es. alcune modalità private) non si può salvare sul dispositivo. */
export class CodaNonDisponibile extends Error {
  constructor() {
    super('Impossibile salvare sul dispositivo: spazio locale non disponibile.');
    this.name = 'CodaNonDisponibile';
  }
}

/**
 * Coda dei movimenti creati offline, salvata nell'archivio dell'utente. Un movimento in coda
 * si modifica o si elimina finché non è in invio. Il signal {@link operazioni} è in ordine di inserimento.
 */
@Injectable({ providedIn: 'root' })
export class CodaMovimentiService {
  private readonly archivioUtente = inject(ArchivioUtenteService);

  private readonly _operazioni = signal<OperazioneInCoda[]>([]);
  readonly operazioni = this._operazioni.asReadonly();
  readonly numero = computed(() => this._operazioni().length);

  private persistenzaChiesta = false;
  private ultimoCreatoIl = 0;

  /** Rilegge la coda dell'utente corrente (all'avvio e al cambio di utente). */
  async carica(): Promise<void> {
    const archivio = await this.archivioUtente.archivio();
    this._operazioni.set(archivio ? await archivio.tutti<OperazioneInCoda>(STORE_CODA) : []);
  }

  /** Dimentica la coda in memoria (dopo il logout; i dati sul dispositivo si eliminano a parte). */
  svuotaMemoria(): void {
    this._operazioni.set([]);
  }

  async accoda(
    abitazioneId: number,
    richiesta: MovimentoRichiesta & { chiaveClient: string },
    anteprima: AnteprimaMovimento,
  ): Promise<OperazioneInCoda> {
    // Istanti strettamente crescenti: l'ordine di invio è quello di inserimento.
    this.ultimoCreatoIl = Math.max(Date.now(), this.ultimoCreatoIl + 1);
    const operazione: OperazioneInCoda = {
      chiaveClient: richiesta.chiaveClient,
      abitazioneId,
      tipo: 'creaMovimento',
      richiesta,
      anteprima,
      stato: 'InAttesa',
      tentativi: 0,
      creatoIl: new Date(this.ultimoCreatoIl).toISOString(),
    };
    await this.salva(operazione);
    this.chiediPersistenza();
    return operazione;
  }

  /** Correzione prima dell'invio: stessa chiave, torna in attesa (anche se era da correggere). */
  async aggiorna(
    chiaveClient: string,
    richiesta: MovimentoRichiesta,
    anteprima: AnteprimaMovimento,
  ): Promise<OperazioneInCoda> {
    const attuale = this.modificabile(chiaveClient);
    const aggiornata: OperazioneInCoda = {
      ...attuale,
      richiesta: { ...richiesta, chiaveClient },
      anteprima,
      stato: 'InAttesa',
      errore: undefined,
      tentativi: 0,
      prossimoTentativoIl: undefined,
    };
    await this.salva(aggiornata);
    return aggiornata;
  }

  /** Il movimento non verrà mai inviato. */
  async elimina(chiaveClient: string): Promise<void> {
    this.modificabile(chiaveClient);
    await this.rimuovi(chiaveClient);
  }

  /** Movimenti in coda di un mese (1-12) dell'abitazione. */
  delMese(abitazioneId: number, anno: number, mese: number): OperazioneInCoda[] {
    const prefisso = `${anno}-${String(mese).padStart(2, '0')}-`;
    return this._operazioni().filter((o) => o.abitazioneId === abitazioneId && o.richiesta.data.startsWith(prefisso));
  }

  /** Scrive l'operazione (nuova o aggiornata) sul dispositivo e nel signal. */
  async salva(operazione: OperazioneInCoda): Promise<void> {
    const archivio = await this.archivioUtente.archivio();
    if (!archivio) {
      throw new CodaNonDisponibile();
    }
    await archivio.scrivi(STORE_CODA, operazione);
    this._operazioni.update((elenco) =>
      [...elenco.filter((o) => o.chiaveClient !== operazione.chiaveClient), operazione].sort((a, b) =>
        a.creatoIl.localeCompare(b.creatoIl),
      ),
    );
  }

  /** Toglie l'operazione dalla coda (inviata o eliminata). */
  async rimuovi(chiaveClient: string): Promise<void> {
    await (await this.archivioUtente.archivio())?.cancella(STORE_CODA, chiaveClient);
    this._operazioni.update((elenco) => elenco.filter((o) => o.chiaveClient !== chiaveClient));
  }

  private modificabile(chiaveClient: string): OperazioneInCoda {
    const operazione = this._operazioni().find((o) => o.chiaveClient === chiaveClient);
    if (!operazione) {
      throw new Error('Il movimento non è più in coda: probabilmente è già stato inviato.');
    }
    if (operazione.stato === 'InInvio') {
      throw new Error('Il movimento è in invio: riprova tra qualche secondo.');
    }
    return operazione;
  }

  /** Alla prima scrittura chiede al browser di non svuotare lo storage (iOS lo fa per i siti poco usati). */
  private chiediPersistenza(): void {
    if (this.persistenzaChiesta) {
      return;
    }
    this.persistenzaChiesta = true;
    void navigator.storage?.persist?.().catch(() => false);
  }
}
