import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';
import { ToastController } from '@ionic/angular';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { Esecuzione } from '../core/modelli';
import { erroreDiRete } from '../core/offline/connettivita.service';

import { RicorrenzeService } from './ricorrenze.service';

/**
 * Generazione dei movimenti e delle bollette ricorrenti dovuti, condivisa tra le schede
 * Movimenti e Bollette: parte alla prima apertura di una delle due, una volta per abitazione
 * nella sessione (il flag è in {@link RicorrenzeService.eseguiUnaVolta}).
 */
@Injectable({ providedIn: 'root' })
export class GenerazioneRicorrenzeService {
  private readonly ricorrenze = inject(RicorrenzeService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly toast = inject(ToastController);
  private readonly router = inject(Router);

  /**
   * Se non già fatto nella sessione registra i dovuti; se ha registrato qualcosa e l'abitazione
   * è ancora quella corrente richiama `ricarica` e lo segnala; gli avvisi (anagrafiche
   * disattivate) in un toast warning. Offline non fa nulla: si genera alla prima apertura online.
   */
  async generaSeNecessario(abitazioneId: number, ricarica: () => Promise<void>): Promise<void> {
    if (!navigator.onLine) {
      return;
    }
    try {
      const esito = await this.ricorrenze.eseguiUnaVolta(abitazioneId);
      if (!esito || this.abitazioneCorrente.abitazioneId() !== abitazioneId) {
        return;
      }
      const messaggio = messaggioGenerazione(esito);
      if (messaggio === null) {
        return;
      }
      await ricarica();
      const conferma = await this.toast.create({ message: messaggio, duration: 3000, color: 'success' });
      await conferma.present();

      const avvisi = esito.ricorrenze.flatMap((r) => r.avvisi);
      if (avvisi.length > 0) {
        const avviso = await this.toast.create({
          message: avvisi.join('\n'),
          duration: 6000,
          color: 'warning',
          buttons: [
            { text: 'Ricorrenze', handler: () => void this.router.navigateByUrl('/tabs/impostazioni/ricorrenze') },
          ],
        });
        await avviso.present();
      }
    } catch (errore) {
      if (!erroreDiRete(errore)) {
        const toast = await this.toast.create({ message: messaggioErrore(errore), duration: 3000, color: 'danger' });
        await toast.present();
      }
    }
  }
}

/**
 * "Registrato 1 movimento ricorrente" / "Registrati N movimenti ricorrenti" se ci sono solo
 * movimenti; con bollette "Registrati da ricorrenze: N movimenti, M bollette"; null se niente.
 */
export function messaggioGenerazione(esito: Pick<Esecuzione, 'movimentiCreati' | 'bolletteCreate'>): string | null {
  const m = esito.movimentiCreati;
  const b = esito.bolletteCreate ?? 0;
  if (b === 0) {
    if (m === 0) {
      return null;
    }
    return m === 1 ? 'Registrato 1 movimento ricorrente' : `Registrati ${m} movimenti ricorrenti`;
  }
  const parti: string[] = [];
  if (m > 0) {
    parti.push(m === 1 ? '1 movimento' : `${m} movimenti`);
  }
  parti.push(b === 1 ? '1 bolletta' : `${b} bollette`);
  return `Registrati da ricorrenze: ${parti.join(', ')}`;
}
