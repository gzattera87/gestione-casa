import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom, timeout } from 'rxjs';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type { FiltriMovimenti, MovimentiMese, Movimento, MovimentoRichiesta } from '../core/modelli';
import { CacheDatiService, type DatiConOrigine, chiaveCache } from '../core/offline/cache-dati.service';

/** Mesi di movimenti conservati sul dispositivo per abitazione (i consultati più di recente). */
export const MESI_IN_CACHE = 6;

/** Oltre questo tempo il salvataggio si considera fallito per la rete (e il movimento va in coda). */
export const TIMEOUT_SALVATAGGIO_MS = 15_000;

/** Movimenti dell'abitazione corrente: /api/v1/abitazioni/{id}/movimenti. */
@Injectable({ providedIn: 'root' })
export class MovimentiService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);
  private readonly cache = inject(CacheDatiService);

  /** Movimenti di un mese (1-12) con i totali, applicando i filtri valorizzati. */
  async mese(anno: number, mese: number, filtri: FiltriMovimenti = {}): Promise<MovimentiMese> {
    return (await this.meseConOrigine(anno, mese, filtri)).dati;
  }

  /**
   * Come {@link mese}, indicando se i dati arrivano dalla cache. Si salva il mese senza filtri;
   * offline i filtri si applicano sul dispositivo al mese salvato.
   */
  meseConOrigine(anno: number, mese: number, filtri: FiltriMovimenti = {}): Promise<DatiConOrigine<MovimentiMese>> {
    const valorizzati = Object.entries(filtri).filter(([, v]) => v !== null && v !== undefined && v !== '');
    let params = new HttpParams().set('anno', anno).set('mese', mese);
    for (const [chiave, valore] of valorizzati) {
      params = params.set(chiave, String(valore));
    }
    const abitazioneId = this.abitazione.abitazioneId();
    const chiave = chiaveCache(abitazioneId, `movimenti:${anno}-${String(mese).padStart(2, '0')}`);
    return this.cache.leggi(chiave, () => this.http.get<MovimentiMese>(this.url(), { params }), {
      salva: valorizzati.length === 0,
      conserva: { prefisso: chiaveCache(abitazioneId, 'movimenti:'), numero: MESI_IN_CACHE },
      daCache: (dati) => filtraMese(dati, filtri),
    });
  }

  /** Con `chiaveClient` un nuovo invio dello stesso movimento non lo duplica. */
  crea(richiesta: MovimentoRichiesta): Promise<Movimento> {
    return firstValueFrom(this.http.post<Movimento>(this.url(), richiesta).pipe(timeout(TIMEOUT_SALVATAGGIO_MS)));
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

/** Filtri dell'elenco applicati sul dispositivo (offline), con i totali ricalcolati come fa il server. */
export function filtraMese(dati: MovimentiMese, filtri: FiltriMovimenti): MovimentiMese {
  const testo = filtri.testo?.trim().toLowerCase();
  const movimenti = dati.movimenti.filter(
    (m) =>
      (!filtri.tipo || m.tipo === filtri.tipo) &&
      (filtri.categoriaId == null || m.categoriaId === filtri.categoriaId) &&
      (filtri.modalitaId == null ||
        m.modalitaPagamentoId === filtri.modalitaId ||
        m.modalitaDestinazioneId === filtri.modalitaId) &&
      (filtri.creatoDa == null || m.creatoDaUtenteId === filtri.creatoDa) &&
      (filtri.fornitoreId == null || m.fornitoreId === filtri.fornitoreId) &&
      (!testo || (m.descrizione ?? '').toLowerCase().includes(testo)),
  );
  if (movimenti.length === dati.movimenti.length) {
    return dati;
  }
  const somma = (tipo: Movimento['tipo']): number =>
    Math.round(movimenti.filter((m) => m.tipo === tipo).reduce((s, m) => s + m.importo * 100, 0)) / 100;
  const totaleEntrate = somma('Entrata');
  const totaleUscite = somma('Uscita');
  return {
    ...dati,
    movimenti,
    totaleEntrate,
    totaleUscite,
    saldo: Math.round((totaleEntrate - totaleUscite) * 100) / 100,
  };
}
