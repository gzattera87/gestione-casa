import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { environment } from '../../environments/environment';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import type {
  AmbitoAnnullamento,
  Categoria,
  ElencoDareAvere,
  ImpostazioniDareAvere,
  ImpostazioniDareAvereRichiesta,
  SaldoGruppo,
  SaldoGruppoRichiesta,
  SaldoRichiesta,
  StatoVoceDareAvere,
  VoceDareAvere,
  VoceDareAvereRichiesta,
} from '../core/modelli';

/**
 * Voci dare/avere: /api/v1/abitazioni/{id}/dare-avere. Voci e saldo riguardano l'abitazione corrente;
 * le impostazioni accettano un'abitazione esplicita (si gestiscono dalle Impostazioni di qualsiasi abitazione).
 * La sezione richiede la connessione: niente cache offline.
 */
@Injectable({ providedIn: 'root' })
export class DareAvereService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);

  elenco(stato: StatoVoceDareAvere = 'aperte'): Promise<ElencoDareAvere> {
    const params = new HttpParams().set('stato', stato);
    return firstValueFrom(this.http.get<ElencoDareAvere>(this.url(), { params }));
  }

  crea(richiesta: VoceDareAvereRichiesta): Promise<VoceDareAvere> {
    return firstValueFrom(this.http.post<VoceDareAvere>(this.url(), richiesta));
  }

  modifica(id: number, richiesta: VoceDareAvereRichiesta): Promise<VoceDareAvere> {
    return firstValueFrom(this.http.put<VoceDareAvere>(this.url(`/${id}`), richiesta));
  }

  /** Elimina la voce; il movimento di saldo si elimina o, se salda altre voci, si riduce. */
  elimina(id: number): Promise<void> {
    return firstValueFrom(this.http.delete<void>(this.url(`/${id}`)));
  }

  /** Salda la voce creando il movimento collegato. */
  salda(id: number, richiesta: SaldoRichiesta): Promise<VoceDareAvere> {
    return firstValueFrom(this.http.post<VoceDareAvere>(this.url(`/${id}/saldo`), richiesta));
  }

  /** Salda più voci insieme con un solo movimento. */
  saldaGruppo(richiesta: SaldoGruppoRichiesta): Promise<SaldoGruppo> {
    return firstValueFrom(this.http.post<SaldoGruppo>(this.url('/saldi'), richiesta));
  }

  /** La voce torna aperta; senza ambito il server annulla tutto il gruppo. */
  annullaSaldo(id: number, ambito?: AmbitoAnnullamento): Promise<VoceDareAvere> {
    const params = ambito ? new HttpParams().set('ambito', ambito) : undefined;
    return firstValueFrom(this.http.delete<VoceDareAvere>(this.url(`/${id}/saldo`), { params }));
  }

  /** Controparti già usate nelle proprie voci che contengono il testo. */
  controparti(testo: string): Promise<string[]> {
    const params = new HttpParams().set('testo', testo);
    return firstValueFrom(this.http.get<string[]>(this.url('/controparti'), { params }));
  }

  impostazioni(abitazioneId?: number): Promise<ImpostazioniDareAvere> {
    return firstValueFrom(this.http.get<ImpostazioniDareAvere>(this.url('/impostazioni', abitazioneId)));
  }

  /** Solo Amministratore. */
  salvaImpostazioni(richiesta: ImpostazioniDareAvereRichiesta, abitazioneId?: number): Promise<ImpostazioniDareAvere> {
    return firstValueFrom(this.http.put<ImpostazioniDareAvere>(this.url('/impostazioni', abitazioneId), richiesta));
  }

  /** Categorie (anche disattivate) di un'abitazione qualsiasi, per la pagina delle impostazioni. */
  categorie(abitazioneId: number): Promise<Categoria[]> {
    const params = new HttpParams().set('includiInattive', true);
    const url = `${environment.apiUrl}/api/v1/abitazioni/${abitazioneId}/categorie`;
    return firstValueFrom(this.http.get<Categoria[]>(url, { params }));
  }

  private url(percorso = '', abitazioneId?: number): string {
    return abitazioneId === undefined
      ? this.abitazione.urlApi(`dare-avere${percorso}`)
      : `${environment.apiUrl}/api/v1/abitazioni/${abitazioneId}/dare-avere${percorso}`;
  }
}
