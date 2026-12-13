import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { ArticoloSpesa, ArticoloSpesaRichiesta, ListaSpesa, ListaSpesaRiepilogo } from '../core/modelli';
import { CacheDatiService, type DatiConOrigine, chiaveCache } from '../core/offline/cache-dati.service';

/** Quante liste aperte restano salvate per abitazione (le eliminate non si accumulano). */
export const LISTE_IN_CACHE = 20;

/**
 * Liste della spesa dell'abitazione corrente: /api/v1/abitazioni/{id}/liste-spesa.
 * Elenco e liste aperte si leggono attraverso la cache: offline restano consultabili in sola lettura;
 * le scritture richiedono la connessione e non vanno in coda.
 */
@Injectable({ providedIn: 'root' })
export class ListeSpesaService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);
  private readonly cache = inject(CacheDatiService);

  elencoConOrigine(): Promise<DatiConOrigine<ListaSpesaRiepilogo[]>> {
    const chiave = chiaveCache(this.abitazione.abitazioneId(), 'liste-spesa');
    return this.cache.leggi(chiave, () => this.http.get<ListaSpesaRiepilogo[]>(this.url()));
  }

  listaConOrigine(listaId: number): Promise<DatiConOrigine<ListaSpesa>> {
    const abitazioneId = this.abitazione.abitazioneId();
    return this.cache.leggi(
      chiaveCache(abitazioneId, `liste-spesa:${listaId}`),
      () => this.http.get<ListaSpesa>(this.url(`/${listaId}`)),
      { conserva: { prefisso: chiaveCache(abitazioneId, 'liste-spesa:'), numero: LISTE_IN_CACHE } },
    );
  }

  crea(nome: string): Promise<ListaSpesaRiepilogo> {
    return firstValueFrom(this.http.post<ListaSpesaRiepilogo>(this.url(), { nome }));
  }

  rinomina(listaId: number, nome: string): Promise<ListaSpesaRiepilogo> {
    return firstValueFrom(this.http.put<ListaSpesaRiepilogo>(this.url(`/${listaId}`), { nome }));
  }

  elimina(listaId: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`/${listaId}`)));
  }

  aggiungiArticolo(listaId: number, richiesta: ArticoloSpesaRichiesta): Promise<ArticoloSpesa> {
    return firstValueFrom(this.http.post<ArticoloSpesa>(this.url(`/${listaId}/articoli`), richiesta));
  }

  modificaArticolo(listaId: number, id: number, richiesta: ArticoloSpesaRichiesta): Promise<ArticoloSpesa> {
    return firstValueFrom(this.http.put<ArticoloSpesa>(this.url(`/${listaId}/articoli/${id}`), richiesta));
  }

  eliminaArticolo(listaId: number, id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`/${listaId}/articoli/${id}`)));
  }

  impostaAcquistato(listaId: number, id: number, acquistato: boolean): Promise<ArticoloSpesa> {
    const url = this.url(`/${listaId}/articoli/${id}/acquistato`);
    return firstValueFrom(this.http.put<ArticoloSpesa>(url, { acquistato }));
  }

  rimuoviAcquistati(listaId: number): Promise<{ rimossi: number }> {
    return firstValueFrom(this.http.delete<{ rimossi: number }>(this.url(`/${listaId}/articoli/acquistati`)));
  }

  private url(percorso = ''): string {
    return this.abitazione.urlApi(`liste-spesa${percorso}`);
  }
}
