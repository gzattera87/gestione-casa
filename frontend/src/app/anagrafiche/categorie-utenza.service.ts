import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { CategoriaUtenza, CategoriaUtenzaRichiesta } from '../core/modelli';
import { CacheDatiService, chiaveCache } from '../core/offline/cache-dati.service';

/** Ordine dell'elenco del server: per nome, senza distinzione maiuscole/minuscole. */
function perNome(a: CategoriaUtenza, b: CategoriaUtenza): number {
  return a.nome.localeCompare(b.nome, 'it', { sensitivity: 'base' }) || a.id - b.id;
}

/**
 * Categorie utenze dell'abitazione corrente: /api/v1/abitazioni/{id}/categorie-utenza.
 * Si scarica sempre l'elenco completo (anche i disattivati) e lo si salva in un'unica voce di cache
 * "<abitazioneId>:categorie-utenza", così offline sono disponibili sia l'elenco dei moduli sia la pagina.
 */
@Injectable({ providedIn: 'root' })
export class CategorieUtenzaService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);
  private readonly cache = inject(CacheDatiService);

  /** Per nome; senza `includiInattive` solo le categorie attive (quelle proponibili nei moduli). */
  async elenco(opzioni: { includiInattive?: boolean } = {}): Promise<CategoriaUtenza[]> {
    const params = new HttpParams().set('includiInattive', true);
    const { dati } = await this.cache.leggi(this.chiave(), () =>
      this.http.get<CategoriaUtenza[]>(this.url(), { params }),
    );
    return opzioni.includiInattive ? dati : dati.filter((f) => f.attiva);
  }

  async crea(richiesta: CategoriaUtenzaRichiesta): Promise<CategoriaUtenza> {
    const creato = await firstValueFrom(this.http.post<CategoriaUtenza>(this.url(), richiesta));
    await this.aggiornaCache(creato.id, creato);
    return creato;
  }

  async modifica(id: number, richiesta: CategoriaUtenzaRichiesta): Promise<CategoriaUtenza> {
    const modificato = await firstValueFrom(this.http.put<CategoriaUtenza>(this.url(id), richiesta));
    await this.aggiornaCache(id, modificato);
    return modificato;
  }

  /**
   * Cancella la categoria, o la disattiva se è assegnata a un'utenza.
   * Restituisce la categoria disattivata, oppure null se è stata cancellata.
   */
  async elimina(id: number): Promise<CategoriaUtenza | null> {
    const disattivato = await firstValueFrom(this.http.delete<CategoriaUtenza | null>(this.url(id)));
    await this.aggiornaCache(id, disattivato ?? null);
    return disattivato ?? null;
  }

  /** Dopo una modifica l'elenco salvato non è più quello del server: lo si allinea alla risposta. */
  private aggiornaCache(id: number, categoria: CategoriaUtenza | null): Promise<void> {
    return this.cache.aggiorna<CategoriaUtenza[]>(this.chiave(), (elenco) =>
      [...elenco.filter((f) => f.id !== id), ...(categoria ? [categoria] : [])].sort(perNome),
    );
  }

  private chiave(): string {
    return chiaveCache(this.abitazione.abitazioneId(), 'categorie-utenza');
  }

  private url(id?: number): string {
    const base = this.abitazione.urlApi('categorie-utenza');
    return id === undefined ? base : `${base}/${id}`;
  }
}
