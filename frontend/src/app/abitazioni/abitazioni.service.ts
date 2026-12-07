import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { environment } from '../../environments/environment';
import type {
  AbitazioneDettaglio,
  AbitazioneRichiesta,
  AnteprimaInvito,
  Invito,
  Membro,
  RuoloAbitazione,
} from '../core/modelli';

const API = `${environment.apiUrl}/api/v1`;

/**
 * Gestione delle abitazioni, dei membri e degli inviti. Gli Id sono espliciti: si può
 * gestire un'abitazione diversa da quella corrente.
 */
@Injectable({ providedIn: 'root' })
export class AbitazioniService {
  private readonly http = inject(HttpClient);

  crea(richiesta: AbitazioneRichiesta): Promise<AbitazioneDettaglio> {
    return firstValueFrom(this.http.post<AbitazioneDettaglio>(`${API}/abitazioni`, richiesta));
  }

  dettaglio(id: number): Promise<AbitazioneDettaglio> {
    return firstValueFrom(this.http.get<AbitazioneDettaglio>(url(id)));
  }

  modifica(id: number, richiesta: AbitazioneRichiesta): Promise<AbitazioneDettaglio> {
    return firstValueFrom(this.http.put<AbitazioneDettaglio>(url(id), richiesta));
  }

  /** Elimina l'abitazione con tutti i suoi dati (solo Amministratore). */
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(url(id)));
  }

  membri(id: number): Promise<Membro[]> {
    return firstValueFrom(this.http.get<Membro[]>(url(id, 'membri')));
  }

  cambiaRuolo(id: number, membroId: number, ruolo: RuoloAbitazione): Promise<void> {
    return firstValueFrom(this.http.put<void>(url(id, `membri/${membroId}`), { ruolo }));
  }

  rimuovi(id: number, membroId: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(url(id, `membri/${membroId}`)));
  }

  /** Esce dall'abitazione; se è l'unico membro l'abitazione viene eliminata. */
  abbandona(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(url(id, 'membri/me')));
  }

  inviti(id: number): Promise<Invito[]> {
    return firstValueFrom(this.http.get<Invito[]>(url(id, 'inviti')));
  }

  generaInvito(id: number, ruolo: RuoloAbitazione): Promise<Invito> {
    return firstValueFrom(this.http.post<Invito>(url(id, 'inviti'), { ruolo }));
  }

  revocaInvito(id: number, invitoId: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(url(id, `inviti/${invitoId}`)));
  }

  /** 410 se l'invito è scaduto, revocato o già usato. */
  anteprimaInvito(codice: string): Promise<AnteprimaInvito> {
    return firstValueFrom(this.http.get<AnteprimaInvito>(`${API}/inviti/${encodeURIComponent(codice)}`));
  }

  accettaInvito(codice: string): Promise<{ abitazioneId: number }> {
    return firstValueFrom(
      this.http.post<{ abitazioneId: number }>(`${API}/inviti/${encodeURIComponent(codice)}/accetta`, null),
    );
  }
}

function url(id: number, risorsa?: string): string {
  const base = `${API}/abitazioni/${id}`;
  return risorsa ? `${base}/${risorsa}` : base;
}
