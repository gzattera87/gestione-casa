import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Fornitore, FornitoreRichiesta } from '../core/modelli';
import { CacheDatiService, chiaveCache } from '../core/offline/cache-dati.service';

/** Ordine dell'elenco del server: per nome, senza distinzione maiuscole/minuscole. */
function perNome(a: Fornitore, b: Fornitore): number {
  return a.nome.localeCompare(b.nome, 'it', { sensitivity: 'base' }) || a.id - b.id;
}

/**
 * Fornitori dell'abitazione corrente: /api/v1/abitazioni/{id}/fornitori.
 * Si scarica sempre l'elenco completo (anche i disattivati) e lo si salva in un'unica voce di cache
 * "<abitazioneId>:fornitori", così offline sono disponibili sia l'elenco dei moduli sia la pagina Fornitori.
 */
@Injectable({ providedIn: 'root' })
export class FornitoriService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);
  private readonly cache = inject(CacheDatiService);

  /** Per nome; senza `includiInattive` solo i fornitori attivi (quelli proponibili nei moduli). */
  async elenco(opzioni: { includiInattive?: boolean } = {}): Promise<Fornitore[]> {
    const params = new HttpParams().set('includiInattive', true);
    const { dati } = await this.cache.leggi(this.chiave(), () => this.http.get<Fornitore[]>(this.url(), { params }));
    return opzioni.includiInattive ? dati : dati.filter((f) => f.attiva);
  }

  async crea(richiesta: FornitoreRichiesta): Promise<Fornitore> {
    const creato = await firstValueFrom(this.http.post<Fornitore>(this.url(), richiesta));
    await this.aggiornaCache(creato.id, creato);
    return creato;
  }

  async modifica(id: number, richiesta: FornitoreRichiesta): Promise<Fornitore> {
    const modificato = await firstValueFrom(this.http.put<Fornitore>(this.url(id), richiesta));
    await this.aggiornaCache(id, modificato);
    return modificato;
  }

  /**
   * Cancella il fornitore, o lo disattiva se è usato da movimenti, ricorrenze, categorie o utenze.
   * Restituisce il fornitore disattivato, oppure null se è stato cancellato.
   */
  async elimina(id: number): Promise<Fornitore | null> {
    const disattivato = await firstValueFrom(this.http.delete<Fornitore | null>(this.url(id)));
    await this.aggiornaCache(id, disattivato ?? null);
    return disattivato ?? null;
  }

  /** Dopo una modifica l'elenco salvato non è più quello del server: lo si allinea alla risposta. */
  private aggiornaCache(id: number, fornitore: Fornitore | null): Promise<void> {
    return this.cache.aggiorna<Fornitore[]>(this.chiave(), (elenco) =>
      [...elenco.filter((f) => f.id !== id), ...(fornitore ? [fornitore] : [])].sort(perNome),
    );
  }

  private chiave(): string {
    return chiaveCache(this.abitazione.abitazioneId(), 'fornitori');
  }

  private url(id?: number): string {
    const base = this.abitazione.urlApi('fornitori');
    return id === undefined ? base : `${base}/${id}`;
  }
}
