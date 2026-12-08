import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { ArretratiRiattivazione, Esecuzione, Ricorrenza, RicorrenzaRichiesta } from '../core/modelli';

/** Movimenti ricorrenti dell'abitazione corrente: /api/v1/abitazioni/{id}/ricorrenze. */
@Injectable({ providedIn: 'root' })
export class RicorrenzeService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);

  elenco(opzioni: { includiInattive?: boolean } = {}): Promise<Ricorrenza[]> {
    const params = opzioni.includiInattive ? new HttpParams().set('includiInattive', true) : undefined;
    return firstValueFrom(this.http.get<Ricorrenza[]>(this.url(), { params }));
  }

  crea(richiesta: RicorrenzaRichiesta): Promise<Ricorrenza> {
    return firstValueFrom(this.http.post<Ricorrenza>(this.url(), richiesta));
  }

  /** Vale solo per le occorrenze non ancora registrate. */
  modifica(id: number, richiesta: RicorrenzaRichiesta): Promise<Ricorrenza> {
    return firstValueFrom(this.http.put<Ricorrenza>(this.url(id), richiesta));
  }

  /** Cancella la ricorrenza (null) o, se ha generato movimenti, la disattiva e la restituisce. */
  async elimina(id: number): Promise<Ricorrenza | null> {
    return (await firstValueFrom(this.http.delete<Ricorrenza | null>(this.url(id)))) ?? null;
  }

  salta(id: number): Promise<Ricorrenza> {
    return firstValueFrom(this.http.post<Ricorrenza>(`${this.url(id)}/salta`, null));
  }

  sospendi(id: number): Promise<Ricorrenza> {
    return firstValueFrom(this.http.post<Ricorrenza>(`${this.url(id)}/sospendi`, null));
  }

  riattiva(id: number, arretrati: ArretratiRiattivazione): Promise<Ricorrenza> {
    return firstValueFrom(this.http.post<Ricorrenza>(`${this.url(id)}/riattiva`, { arretrati }));
  }

  /** Abitazioni per cui la generazione è già stata chiesta in questa sessione. */
  private readonly eseguite = new Set<number>();

  /** Registra i movimenti dovuti fino a oggi. */
  esegui(): Promise<Esecuzione> {
    return firstValueFrom(this.http.post<Esecuzione>(`${this.url()}/esegui`, null));
  }

  /**
   * Registra i movimenti dovuti alla prima apertura dell'abitazione nella sessione; null se già fatto.
   * Se la chiamata fallisce si riproverà alla prossima apertura.
   */
  async eseguiUnaVolta(abitazioneId: number): Promise<Esecuzione | null> {
    if (this.eseguite.has(abitazioneId)) {
      return null;
    }
    this.eseguite.add(abitazioneId);
    try {
      return await this.esegui();
    } catch (errore) {
      this.eseguite.delete(abitazioneId);
      throw errore;
    }
  }

  private url(id?: number): string {
    const base = this.abitazione.urlApi('ricorrenze');
    return id === undefined ? base : `${base}/${id}`;
  }
}
