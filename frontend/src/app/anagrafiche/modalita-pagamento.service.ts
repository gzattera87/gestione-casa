import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { ModalitaPagamento, ModalitaPagamentoRichiesta, Saldi, VoceOrdine } from '../core/modelli';
import { CacheDatiService, chiaveCache } from '../core/offline/cache-dati.service';

/** Modalità di pagamento dell'abitazione corrente: /api/v1/abitazioni/{id}/modalita-pagamento. */
@Injectable({ providedIn: 'root' })
export class ModalitaPagamentoService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);
  private readonly cache = inject(CacheDatiService);

  elenco(opzioni: { includiInattive?: boolean } = {}): Promise<ModalitaPagamento[]> {
    const params = opzioni.includiInattive ? new HttpParams().set('includiInattive', true) : undefined;
    const chiave = chiaveCache(this.abitazione.abitazioneId(), `modalita?${params?.toString() ?? ''}`);
    return this.cache
      .leggi(chiave, () => this.http.get<ModalitaPagamento[]>(this.url(), { params }))
      .then((r) => r.dati);
  }

  crea(richiesta: ModalitaPagamentoRichiesta): Promise<ModalitaPagamento> {
    return firstValueFrom(this.http.post<ModalitaPagamento>(this.url(), richiesta));
  }

  modifica(id: number, richiesta: ModalitaPagamentoRichiesta): Promise<ModalitaPagamento> {
    return firstValueFrom(this.http.put<ModalitaPagamento>(this.url(id), richiesta));
  }

  /** Cancella la modalità, o la disattiva se è usata da movimenti. */
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(id)));
  }

  impostaPredefinita(id: number): Promise<void> {
    return firstValueFrom(this.http.post<void>(this.url(`${id}/predefinita`), null));
  }

  /** Saldo corrente delle modalità attive e totale complessivo. */
  saldi(): Promise<Saldi> {
    return firstValueFrom(this.http.get<Saldi>(this.url('saldi')));
  }

  riordina(voci: VoceOrdine[]): Promise<void> {
    return firstValueFrom(this.http.put<void>(this.url('ordine'), voci));
  }

  private url(suffisso?: number | string): string {
    const base = this.abitazione.urlApi('modalita-pagamento');
    return suffisso === undefined ? base : `${base}/${suffisso}`;
  }
}
