import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { FiltriMovimenti, MovimentiMese, Movimento, MovimentoRichiesta } from '../core/modelli';

/** Movimenti dell'abitazione corrente: /api/v1/abitazioni/{id}/movimenti. */
@Injectable({ providedIn: 'root' })
export class MovimentiService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);

  /** Movimenti di un mese (1-12) con i totali, applicando i filtri valorizzati. */
  mese(anno: number, mese: number, filtri: FiltriMovimenti = {}): Promise<MovimentiMese> {
    let params = new HttpParams().set('anno', anno).set('mese', mese);
    for (const [chiave, valore] of Object.entries(filtri)) {
      if (valore !== null && valore !== undefined && valore !== '') {
        params = params.set(chiave, String(valore));
      }
    }
    return firstValueFrom(this.http.get<MovimentiMese>(this.url(), { params }));
  }

  crea(richiesta: MovimentoRichiesta): Promise<Movimento> {
    return firstValueFrom(this.http.post<Movimento>(this.url(), richiesta));
  }

  modifica(id: number, richiesta: MovimentoRichiesta): Promise<Movimento> {
    return firstValueFrom(this.http.put<Movimento>(this.url(id), richiesta));
  }

  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(id)));
  }

  private url(id?: number): string {
    const base = this.abitazione.urlApi('movimenti');
    return id === undefined ? base : `${base}/${id}`;
  }
}
