import { Injectable, inject } from '@angular/core';
import { type Observable, TimeoutError, firstValueFrom, timeout } from 'rxjs';

import { ArchivioUtenteService, STORE_CACHE } from './archivio-locale';
import { ConnettivitaService, erroreDiRete } from './connettivita.service';

/** Oltre questo tempo una lettura si considera fallita per la rete e si usano i dati salvati. */
export const TIMEOUT_LETTURA_MS = 8000;

export interface DatiConOrigine<T> {
  dati: T;
  origine: 'server' | 'cache';
  /** Quando i dati in cache sono stati scaricati (ISO); null se arrivano dal server. */
  salvatoIl: string | null;
}

interface VoceCache<T> {
  dati: T;
  salvatoIl: string;
}

export interface OpzioniLettura<T> {
  /** false = risposta da non salvare (es. con filtri); la cache si legge comunque se offline. */
  salva?: boolean;
  /** Tiene solo le `numero` voci salvate più di recente tra quelle che iniziano con `prefisso`. */
  conserva?: { prefisso: string; numero: number };
  /** Applicata ai soli dati letti dalla cache (es. filtri calcolati sul dispositivo). */
  daCache?: (dati: T) => T;
}

/** Offline e senza dati salvati per la risorsa richiesta (es. un mese mai consultato). */
export class DatiNonDisponibiliOffline extends Error {
  constructor() {
    super('Dati non disponibili offline');
    this.name = 'DatiNonDisponibiliOffline';
  }
}

/** Chiave della cache di una risorsa dell'abitazione: "12:categorie", "12:movimenti:2027-01". */
export function chiaveCache(abitazioneId: number | null, risorsa: string): string {
  if (abitazioneId === null) {
    throw new Error('Nessuna abitazione corrente.');
  }
  return `${abitazioneId}:${risorsa}`;
}

/**
 * Cache esplicita dei dati letti (design D3). Online chiama il server e salva la risposta;
 * offline, o se la chiamata fallisce per la rete o va oltre {@link TIMEOUT_LETTURA_MS},
 * restituisce gli ultimi dati salvati con la loro data. Cosa funziona offline: docs/offline.md.
 */
@Injectable({ providedIn: 'root' })
export class CacheDatiService {
  private readonly archivioUtente = inject(ArchivioUtenteService);
  private readonly connettivita = inject(ConnettivitaService);

  async leggi<T>(
    chiave: string,
    carica: () => Observable<T>,
    opzioni: OpzioniLettura<T> = {},
  ): Promise<DatiConOrigine<T>> {
    // Solo il browser decide di non provare: il server "irraggiungibile" si riprova a ogni lettura.
    if (navigator.onLine !== false) {
      try {
        const dati = await firstValueFrom(carica().pipe(timeout(TIMEOUT_LETTURA_MS)));
        if (opzioni.salva !== false) {
          await this.salva(chiave, dati, opzioni.conserva);
        }
        return { dati, origine: 'server', salvatoIl: null };
      } catch (errore) {
        if (!erroreDiRete(errore)) {
          throw errore;
        }
        if (errore instanceof TimeoutError) {
          this.connettivita.segnalaErroreRete();
        }
      }
    }

    const voce = await this.voce<T>(chiave);
    if (!voce) {
      throw new DatiNonDisponibiliOffline();
    }
    const dati = opzioni.daCache ? opzioni.daCache(voce.dati) : voce.dati;
    return { dati, origine: 'cache', salvatoIl: voce.salvatoIl };
  }

  /** Modifica i dati salvati, se ci sono, senza cambiarne la data (es. un movimento appena sincronizzato). */
  async aggiorna<T>(chiave: string, modifica: (dati: T) => T): Promise<void> {
    try {
      const archivio = await this.archivioUtente.archivio();
      const voce = await archivio?.leggi<VoceCache<T>>(STORE_CACHE, chiave);
      if (archivio && voce) {
        await archivio.scrivi(STORE_CACHE, { ...voce, dati: modifica(voce.dati) }, chiave);
      }
    } catch {
      // Solo la cache resta indietro: si riallinea alla prossima lettura online.
    }
  }

  private async voce<T>(chiave: string): Promise<VoceCache<T> | undefined> {
    try {
      return await (await this.archivioUtente.archivio())?.leggi<VoceCache<T>>(STORE_CACHE, chiave);
    } catch {
      return undefined;
    }
  }

  /** Errori dello storage (quota, modalità privata) non bloccano l'app: si perde solo la cache. */
  private async salva<T>(chiave: string, dati: T, conserva?: OpzioniLettura<T>['conserva']): Promise<void> {
    try {
      const archivio = await this.archivioUtente.archivio();
      if (!archivio) {
        return;
      }
      await archivio.scrivi(STORE_CACHE, { dati, salvatoIl: new Date().toISOString() } satisfies VoceCache<T>, chiave);
      if (conserva) {
        const chiavi = (await archivio.chiavi(STORE_CACHE)).filter((c) => c.startsWith(conserva.prefisso));
        if (chiavi.length > conserva.numero) {
          const voci = await Promise.all(
            chiavi.map(async (c) => ({
              c,
              il: (await archivio.leggi<VoceCache<unknown>>(STORE_CACHE, c))?.salvatoIl ?? '',
            })),
          );
          voci.sort((a, b) => b.il.localeCompare(a.il));
          await Promise.all(voci.slice(conserva.numero).map((v) => archivio.cancella(STORE_CACHE, v.c)));
        }
      }
    } catch {
      // Cache non aggiornata: al prossimo accesso offline si vedranno dati più vecchi.
    }
  }
}
