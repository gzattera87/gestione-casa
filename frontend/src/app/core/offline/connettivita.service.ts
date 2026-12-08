import { HttpErrorResponse, type HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { TimeoutError, tap } from 'rxjs';

import { environment } from '../../../environments/environment';

/**
 * Errore che un nuovo tentativo può risolvere senza cambiare la richiesta: rete assente
 * (status 0, anche per il token non rinnovabile offline) o timeout.
 */
export function erroreDiRete(errore: unknown): boolean {
  return (errore instanceof HttpErrorResponse && errore.status === 0) || errore instanceof TimeoutError;
}

/**
 * Stato della connessione: offline se il browser lo dice (`navigator.onLine`) o se l'ultima
 * chiamata alle API è fallita per la rete (copertura assente con il Wi-Fi "connesso").
 */
@Injectable({ providedIn: 'root' })
export class ConnettivitaService {
  private readonly browserOnline = signal(typeof navigator === 'undefined' ? true : navigator.onLine);
  private readonly serverIrraggiungibile = signal(false);
  private readonly allaRiconnessione: (() => void)[] = [];

  readonly online = computed(() => this.browserOnline() && !this.serverIrraggiungibile());

  constructor() {
    window.addEventListener('online', () => {
      this.browserOnline.set(true);
      // Con la rete di nuovo disponibile si riprova a contattare il server.
      this.serverIrraggiungibile.set(false);
      this.allaRiconnessione.forEach((azione) => azione());
    });
    window.addEventListener('offline', () => this.browserOnline.set(false));
  }

  /** Azione da eseguire quando il browser torna online (es. sincronizzazione). */
  quandoTornaOnline(azione: () => void): void {
    this.allaRiconnessione.push(azione);
  }

  segnalaErroreRete(): void {
    this.serverIrraggiungibile.set(true);
  }

  segnalaServerRaggiunto(): void {
    this.serverIrraggiungibile.set(false);
  }
}

/** Aggiorna lo stato della connessione con l'esito delle chiamate alle API. */
export const connettivitaInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiUrl)) {
    return next(req);
  }
  const connettivita = inject(ConnettivitaService);
  return next(req).pipe(
    tap({
      next: (evento) => {
        if (evento instanceof HttpResponse) {
          connettivita.segnalaServerRaggiunto();
        }
      },
      error: (errore: unknown) => {
        if (erroreDiRete(errore)) {
          connettivita.segnalaErroreRete();
        } else if (errore instanceof HttpErrorResponse) {
          // Una risposta di errore arriva comunque dal server.
          connettivita.segnalaServerRaggiunto();
        }
      },
    }),
  );
};
