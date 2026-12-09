import { Injectable, type Provider } from '@angular/core';

import { environment } from '../../environments/environment';

import { type MessaggioPush, MessaggisticaFirebase, PiattaformaBrowser, VAPID_KEY } from './notifiche.service';

/**
 * Simulazione di Firebase Cloud Messaging per i test e2e (Playwright): con `ng serve` non c'è il
 * service worker e i token FCM veri non si possono ottenere. Il test imposta
 * `window.__casaNotificheE2E = { token }` prima dell'avvio; in produzione è ignorata.
 */
export interface NotificheE2E {
  token: string;
  /** Valorizzata dall'app: il test la chiama per simulare un messaggio in primo piano. */
  ricevi?: (messaggio: MessaggioPush) => void;
}

@Injectable()
class PiattaformaE2E extends PiattaformaBrowser {
  override async registrazioneServiceWorker(): Promise<ServiceWorkerRegistration | undefined> {
    return {} as ServiceWorkerRegistration;
  }
}

export function providersNotificheE2E(): Provider[] {
  const finta = (globalThis as { __casaNotificheE2E?: NotificheE2E }).__casaNotificheE2E;
  if (environment.production || !finta) {
    return [];
  }
  const messaggistica: Pick<MessaggisticaFirebase, keyof MessaggisticaFirebase> = {
    supportata: async () => true,
    token: async () => finta.token,
    eliminaToken: async () => undefined,
    inPrimoPiano: (callback) => {
      finta.ricevi = callback;
    },
  };
  return [
    { provide: VAPID_KEY, useValue: 'chiave-vapid-e2e' },
    { provide: MessaggisticaFirebase, useValue: messaggistica },
    { provide: PiattaformaBrowser, useClass: PiattaformaE2E },
  ];
}
