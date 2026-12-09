import { SDK_VERSION } from 'firebase/app';
import pacchettoFirebase from 'firebase/package.json';

import { environment } from '../../environments/environment';

import { FILE_SERVICE_WORKER, urlServiceWorker } from './notifiche-sw';

describe('urlServiceWorker', () => {
  const parametri = (): URLSearchParams => new URL(urlServiceWorker(), 'https://casa.test/').searchParams;

  it('registra casa-sw.js', () => {
    expect(urlServiceWorker().startsWith(`${FILE_SERVICE_WORKER}?`)).toBe(true);
  });

  it('gli script compat del worker sono della stessa versione del pacchetto firebase', () => {
    expect(SDK_VERSION).toBe(pacchettoFirebase.version);
    expect(parametri().get('firebase')).toBe(pacchettoFirebase.version);
  });

  it('passa la configurazione pubblica del progetto Firebase', () => {
    const p = parametri();
    expect(p.get('projectId')).toBe(environment.firebase.projectId);
    expect(p.get('apiKey')).toBe(environment.firebase.apiKey);
    expect(p.get('messagingSenderId')).toBe(environment.firebase.messagingSenderId);
    expect(p.get('appId')).toBe(environment.firebase.appId);
  });
});
