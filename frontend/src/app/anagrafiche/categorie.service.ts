import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Categoria, CategoriaRichiesta, TipoCategoria, VoceOrdine } from '../core/modelli';

/** Categorie dell'abitazione corrente: /api/v1/abitazioni/{id}/categorie. */
@Injectable({ providedIn: 'root' })
export class CategorieService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);

  elenco(opzioni: { tipo?: TipoCategoria; includiInattive?: boolean } = {}): Promise<Categoria[]> {
    let params = new HttpParams();
    if (opzioni.tipo) {
      params = params.set('tipo', opzioni.tipo);
    }
    if (opzioni.includiInattive) {
      params = params.set('includiInattive', true);
    }
    return firstValueFrom(this.http.get<Categoria[]>(this.url(), { params }));
  }

  crea(richiesta: CategoriaRichiesta): Promise<Categoria> {
    return firstValueFrom(this.http.post<Categoria>(this.url(), richiesta));
  }

  modifica(id: number, richiesta: CategoriaRichiesta): Promise<Categoria> {
    return firstValueFrom(this.http.put<Categoria>(this.url(id), richiesta));
  }

  /** Cancella la categoria, o la disattiva se è usata da movimenti. */
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(id)));
  }

  riordina(voci: VoceOrdine[]): Promise<void> {
    return firstValueFrom(this.http.put<void>(this.url('ordine'), voci));
  }

  private url(suffisso?: number | string): string {
    const base = this.abitazione.urlApi('categorie');
    return suffisso === undefined ? base : `${base}/${suffisso}`;
  }
}
