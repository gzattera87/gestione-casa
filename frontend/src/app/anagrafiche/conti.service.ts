import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Conto, ContoRichiesta, SaldiConti, VoceOrdine } from '../core/modelli';
import { CacheDatiService, type DatiConOrigine, chiaveCache } from '../core/offline/cache-dati.service';

/**
 * Anagrafica dei conti dell'abitazione corrente: /api/v1/abitazioni/{id}/conti.
 * Da non confondere con i "conti tra membri" della ripartizione (ripartizione/conti.page).
 * Elenco e saldi si leggono attraverso la cache: offline restano consultabili in sola lettura;
 * le scritture richiedono la connessione e non vanno in coda.
 */
@Injectable({ providedIn: 'root' })
export class ContiService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);
  private readonly cache = inject(CacheDatiService);

  /** Conti per ordine e nome, con l'indicazione se arrivano dalla cache. */
  elencoConOrigine(opzioni: { includiInattivi?: boolean } = {}): Promise<DatiConOrigine<Conto[]>> {
    const params = opzioni.includiInattivi ? new HttpParams().set('includiInattivi', true) : undefined;
    const chiave = chiaveCache(this.abitazione.abitazioneId(), `conti?${params?.toString() ?? ''}`);
    return this.cache.leggi(chiave, () => this.http.get<Conto[]>(this.url(), { params }));
  }

  /** Senza `includiInattivi` solo i conti attivi (quelli proponibili nella modalità). */
  elenco(opzioni: { includiInattivi?: boolean } = {}): Promise<Conto[]> {
    return this.elencoConOrigine(opzioni).then((r) => r.dati);
  }

  /** Saldo corrente dei conti attivi e totale: quelli dell'ultimo caricamento se offline. */
  saldiConOrigine(): Promise<DatiConOrigine<SaldiConti>> {
    const chiave = chiaveCache(this.abitazione.abitazioneId(), 'conti/saldi');
    return this.cache.leggi(chiave, () => this.http.get<SaldiConti>(this.url('saldi')));
  }

  dettaglio(id: number): Promise<Conto> {
    return firstValueFrom(this.http.get<Conto>(this.url(id)));
  }

  crea(richiesta: ContoRichiesta): Promise<Conto> {
    return firstValueFrom(this.http.post<Conto>(this.url(), richiesta));
  }

  modifica(id: number, richiesta: ContoRichiesta): Promise<Conto> {
    return firstValueFrom(this.http.put<Conto>(this.url(id), richiesta));
  }

  /** Cancella il conto, o lo disattiva se ha modalità collegate. */
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(id)));
  }

  riordina(voci: VoceOrdine[]): Promise<void> {
    return firstValueFrom(this.http.put<void>(this.url('ordine'), voci));
  }

  private url(suffisso?: number | string): string {
    const base = this.abitazione.urlApi('conti');
    return suffisso === undefined ? base : `${base}/${suffisso}`;
  }
}
