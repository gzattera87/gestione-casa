import { inject } from '@angular/core';
import { type CanActivateFn, Router } from '@angular/router';

import { AbitazioneCorrenteService } from './abitazione-corrente.service';

/** Parametro con cui le notifiche indicano l'abitazione: /tabs/bollette?abitazione=7. */
export const PARAMETRO_ABITAZIONE = 'abitazione';

/**
 * Apertura da una notifica: seleziona come corrente l'abitazione indicata, se l'utente ne è ancora
 * membro (altrimenti resta quella attuale), e apre la pagina senza il parametro.
 */
export const abitazioneDaNotificaGuard: CanActivateFn = async (route, state) => {
  const abitazioneCorrente = inject(AbitazioneCorrenteService);
  const router = inject(Router);
  const valore = route.queryParamMap.get(PARAMETRO_ABITAZIONE);
  if (valore === null) {
    return true;
  }

  const abitazioneId = Number(valore);
  try {
    await abitazioneCorrente.inizializza();
    if (Number.isInteger(abitazioneId)) {
      await abitazioneCorrente.seleziona(abitazioneId);
    }
  } catch {
    // Profilo non caricabile (es. offline senza dati salvati): la pagina mostrerà l'errore.
  }

  const url = router.parseUrl(state.url);
  delete url.queryParams[PARAMETRO_ABITAZIONE];
  return url;
};
