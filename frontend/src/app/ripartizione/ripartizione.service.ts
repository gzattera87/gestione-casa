import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { environment } from '../../environments/environment';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type {
  DettaglioRipartizione,
  ImpostazioniRipartizione,
  ImpostazioniRipartizioneRichiesta,
  Regolamento,
  RegolamentoRichiesta,
  SaldiRipartizione,
} from '../core/modelli';

/**
 * Ripartizione delle spese: /api/v1/abitazioni/{id}/ripartizione. Le impostazioni accettano
 * un'abitazione esplicita (si gestiscono dalle Impostazioni di qualsiasi abitazione); saldi e
 * regolamenti riguardano l'abitazione corrente.
 */
@Injectable({ providedIn: 'root' })
export class RipartizioneService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);

  impostazioni(abitazioneId?: number): Promise<ImpostazioniRipartizione> {
    return firstValueFrom(this.http.get<ImpostazioniRipartizione>(this.url('', abitazioneId)));
  }

  /** Solo Amministratore: attivazione, data di inizio e pesi dei membri. */
  salvaImpostazioni(
    richiesta: ImpostazioniRipartizioneRichiesta,
    abitazioneId?: number,
  ): Promise<ImpostazioniRipartizione> {
    return firstValueFrom(this.http.put<ImpostazioniRipartizione>(this.url('', abitazioneId), richiesta));
  }

  /** Saldi tra i membri e trasferimenti suggeriti; con `al` (data ISO) fino a quella data. */
  saldi(al?: string | null): Promise<SaldiRipartizione> {
    const params = al ? new HttpParams().set('al', al) : undefined;
    return firstValueFrom(this.http.get<SaldiRipartizione>(this.url('/saldi'), { params }));
  }

  /** Uscite ripartite di un mese (1-12) pagate da una persona o in cui ha una quota. */
  dettaglio(utenteId: number, anno: number, mese: number): Promise<DettaglioRipartizione> {
    const params = new HttpParams().set('utenteId', utenteId).set('anno', anno).set('mese', mese);
    return firstValueFrom(this.http.get<DettaglioRipartizione>(this.url('/dettaglio'), { params }));
  }

  regolamenti(): Promise<Regolamento[]> {
    return firstValueFrom(this.http.get<Regolamento[]>(this.url('/regolamenti')));
  }

  creaRegolamento(richiesta: RegolamentoRichiesta): Promise<Regolamento> {
    return firstValueFrom(this.http.post<Regolamento>(this.url('/regolamenti'), richiesta));
  }

  modificaRegolamento(id: number, richiesta: RegolamentoRichiesta): Promise<Regolamento> {
    return firstValueFrom(this.http.put<Regolamento>(this.url(`/regolamenti/${id}`), richiesta));
  }

  eliminaRegolamento(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`/regolamenti/${id}`)));
  }

  private url(percorso: string, abitazioneId?: number): string {
    return abitazioneId === undefined
      ? this.abitazione.urlApi(`ripartizione${percorso}`)
      : `${environment.apiUrl}/api/v1/abitazioni/${abitazioneId}/ripartizione${percorso}`;
  }
}
