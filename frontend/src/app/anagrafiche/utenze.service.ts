import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Utenza, UtenzaRichiesta } from '../core/modelli';

/** Utenze dell'abitazione corrente: /api/v1/abitazioni/{id}/utenze. */
@Injectable({ providedIn: 'root' })
export class UtenzeService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);

  elenco(opzioni: { includiInattive?: boolean } = {}): Promise<Utenza[]> {
    const params = opzioni.includiInattive ? new HttpParams().set('includiInattive', true) : undefined;
    return firstValueFrom(this.http.get<Utenza[]>(this.url(), { params }));
  }

  crea(richiesta: UtenzaRichiesta): Promise<Utenza> {
    return firstValueFrom(this.http.post<Utenza>(this.url(), richiesta));
  }

  modifica(id: number, richiesta: UtenzaRichiesta): Promise<Utenza> {
    return firstValueFrom(this.http.put<Utenza>(this.url(id), richiesta));
  }

  /** Cancella l'utenza, o la disattiva se ha bollette. */
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(id)));
  }

  private url(id?: number): string {
    const base = this.abitazione.urlApi('utenze');
    return id === undefined ? base : `${base}/${id}`;
  }
}
