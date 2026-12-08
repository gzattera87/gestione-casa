import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { Bolletta, BollettaRichiesta, FiltriBollette, PagamentoRichiesta } from '../core/modelli';
import { CacheDatiService, type DatiConOrigine, chiaveCache } from '../core/offline/cache-dati.service';

/** Bollette dell'abitazione corrente: /api/v1/abitazioni/{id}/bollette. */
@Injectable({ providedIn: 'root' })
export class BolletteService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);
  private readonly cache = inject(CacheDatiService);

  /** Scadute e in scadenza in cima, poi le altre per scadenza decrescente. Solo i filtri valorizzati. */
  async elenco(filtri: FiltriBollette = {}): Promise<Bolletta[]> {
    return (await this.elencoConOrigine(filtri)).dati;
  }

  /** Come {@link elenco}, indicando se i dati arrivano dalla cache (una voce per combinazione di filtri). */
  elencoConOrigine(filtri: FiltriBollette = {}): Promise<DatiConOrigine<Bolletta[]>> {
    let params = new HttpParams();
    for (const [chiave, valore] of Object.entries(filtri)) {
      if (valore !== null && valore !== undefined && valore !== '') {
        params = params.set(chiave, String(valore));
      }
    }
    const chiave = chiaveCache(this.abitazione.abitazioneId(), `bollette?${params.toString()}`);
    return this.cache.leggi(chiave, () => this.http.get<Bolletta[]>(this.url(), { params }));
  }

  dettaglio(id: number): Promise<Bolletta> {
    return firstValueFrom(this.http.get<Bolletta>(this.url(id)));
  }

  crea(richiesta: BollettaRichiesta): Promise<Bolletta> {
    return firstValueFrom(this.http.post<Bolletta>(this.url(), richiesta));
  }

  modifica(id: number, richiesta: BollettaRichiesta): Promise<Bolletta> {
    return firstValueFrom(this.http.put<Bolletta>(this.url(id), richiesta));
  }

  /** Elimina la bolletta e, se pagata, il movimento collegato. */
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(id)));
  }

  /** Segna come pagata creando il movimento collegato. */
  paga(id: number, richiesta: PagamentoRichiesta): Promise<Bolletta> {
    return firstValueFrom(this.http.post<Bolletta>(this.url(`${id}/pagamento`), richiesta));
  }

  /** Elimina il movimento collegato: la bolletta torna da pagare. */
  annullaPagamento(id: number): Promise<Bolletta> {
    return firstValueFrom(this.http.delete<Bolletta>(this.url(`${id}/pagamento`)));
  }

  private url(suffisso?: number | string): string {
    const base = this.abitazione.urlApi('bollette');
    return suffisso === undefined ? base : `${base}/${suffisso}`;
  }
}
