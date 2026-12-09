import { SDK_VERSION } from 'firebase/app';

import { environment } from '../../environments/environment';

/** Service worker combinato Angular + FCM (src/casa-sw.js, copiato tra gli asset). */
export const FILE_SERVICE_WORKER = 'casa-sw.js';

/**
 * URL di registrazione del service worker. Passa la versione dell'SDK Firebase inclusa nell'app,
 * così gli script compat caricati dal worker sono sempre della stessa versione del pacchetto
 * `firebase` (un aggiornamento del pacchetto cambia l'URL e quindi aggiorna il worker), e la
 * configurazione pubblica del progetto, diversa tra gli ambienti.
 */
export function urlServiceWorker(versione: string = SDK_VERSION): string {
  const { apiKey, projectId, messagingSenderId, appId } = environment.firebase;
  const parametri = new URLSearchParams({ firebase: versione, apiKey, projectId, messagingSenderId, appId });
  return `${FILE_SERVICE_WORKER}?${parametri.toString()}`;
}
