import { Injectable, signal } from '@angular/core';

/**
 * Stato del sincronizzatore letto dall'interfaccia (indicatori, pagine), senza le sue dipendenze:
 * lo scrive solo SincronizzazioneService.
 */
@Injectable({ providedIn: 'root' })
export class StatoSincronizzazioneService {
  /** Un ciclo di invio è in corso. */
  readonly inCorso = signal(false);
  /** Cresce quando dei movimenti sono stati registrati: le pagine ricaricano i dati. */
  readonly sincronizzati = signal(0);
}
