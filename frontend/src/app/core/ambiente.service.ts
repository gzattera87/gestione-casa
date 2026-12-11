import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { environment } from '../../environments/environment';

/**
 * Ambiente del database usato dal backend (dev, locale, produzione), letto da /health.
 * Fuori produzione l'app lo mostra, per non confondere dati di prova e dati reali.
 */
@Injectable({ providedIn: 'root' })
export class AmbienteService {
  private readonly http = inject(HttpClient);

  readonly ambiente = signal<string | null>(null);

  /** Versione completa delle API, o null se il backend non la dichiara o non risponde. */
  readonly versioneApi = signal<string | null>(null);

  /** Etichetta da mostrare, o null in produzione (o se il backend non risponde). */
  readonly etichetta = computed(() => {
    const ambiente = this.ambiente();
    return ambiente && ambiente !== 'produzione' ? ambiente.toUpperCase() : null;
  });

  async carica(): Promise<void> {
    try {
      const risposta = await firstValueFrom(
        this.http.get<{ ambiente?: string; versione?: string }>(`${environment.apiUrl}/health`),
      );
      this.ambiente.set(risposta.ambiente ?? null);
      this.versioneApi.set(risposta.versione ?? null);
    } catch {
      // Backend irraggiungibile: nessuna etichetta, gli errori li mostrano le pagine.
    }
  }
}
