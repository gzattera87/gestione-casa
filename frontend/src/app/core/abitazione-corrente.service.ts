import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Preferences } from '@capacitor/preferences';

import { environment } from '../../environments/environment';

import type { AbitazioneUtente, Me } from './modelli';
import { CacheDatiService } from './offline/cache-dati.service';

const CHIAVE_PREFERENZA = 'abitazioneCorrenteId';

/**
 * Abitazione su cui lavora l'app. Si inizializza da GET /api/v1/me e dall'ultima scelta
 * salvata sul dispositivo. I servizi di feature costruiscono gli URL con `urlApi()`
 * e, leggendo il signal, ricaricano i dati quando l'abitazione cambia.
 */
@Injectable({ providedIn: 'root' })
export class AbitazioneCorrenteService {
  private readonly http = inject(HttpClient);
  private readonly cache = inject(CacheDatiService);

  private readonly _me = signal<Me | null>(null);
  private readonly _abitazioneId = signal<number | null>(null);
  private caricamento: Promise<void> | null = null;

  readonly me = this._me.asReadonly();
  readonly abitazioni = computed<AbitazioneUtente[]>(() => this._me()?.abitazioni ?? []);
  readonly abitazioneId = this._abitazioneId.asReadonly();
  readonly abitazione = computed(() => this.abitazioni().find((a) => a.id === this._abitazioneId()) ?? null);

  /** Carica profilo e abitazioni una sola volta (anche con chiamate concorrenti). */
  inizializza(): Promise<void> {
    this.caricamento ??= this.carica().catch((errore) => {
      this.caricamento = null;
      throw errore;
    });
    return this.caricamento;
  }

  /** Ricarica profilo e abitazioni (es. dopo aver accettato un invito). */
  aggiorna(): Promise<void> {
    this.caricamento = null;
    return this.inizializza();
  }

  async seleziona(abitazioneId: number): Promise<void> {
    if (!this.abitazioni().some((a) => a.id === abitazioneId)) {
      return;
    }
    this._abitazioneId.set(abitazioneId);
    await Preferences.set({ key: CHIAVE_PREFERENZA, value: String(abitazioneId) });
  }

  /** URL di una risorsa dell'abitazione corrente, es. urlApi('movimenti'). */
  urlApi(risorsa: string): string {
    const id = this._abitazioneId();
    if (id === null) {
      throw new Error('Nessuna abitazione corrente.');
    }
    return `${environment.apiUrl}/api/v1/abitazioni/${id}/${risorsa}`;
  }

  /** All'uscita: dimentica i dati in memoria e la scelta salvata sul dispositivo. */
  async reimposta(): Promise<void> {
    this.caricamento = null;
    this._me.set(null);
    this._abitazioneId.set(null);
    await Preferences.remove({ key: CHIAVE_PREFERENZA });
  }

  private async carica(): Promise<void> {
    // Offline: profilo e abitazioni salvati all'ultimo accesso (chiave "me", fuori dalle abitazioni).
    const { dati: me } = await this.cache.leggi('me', () => this.http.get<Me>(`${environment.apiUrl}/api/v1/me`));
    this._me.set(me);

    const { value } = await Preferences.get({ key: CHIAVE_PREFERENZA });
    const salvata = value === null ? null : Number(value);
    const scelta = me.abitazioni.find((a) => a.id === salvata) ?? me.abitazioni[0] ?? null;

    if (scelta) {
      await this.seleziona(scelta.id);
    } else {
      this._abitazioneId.set(null);
    }
  }
}
