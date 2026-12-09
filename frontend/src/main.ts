import { registerLocaleData } from '@angular/common';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import localeIt from '@angular/common/locales/it';
import { LOCALE_ID, isDevMode } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import {
  PreloadAllModules,
  RouteReuseStrategy,
  provideRouter,
  withComponentInputBinding,
  withPreloading,
} from '@angular/router';
import { provideServiceWorker } from '@angular/service-worker';
import { IonicRouteStrategy, provideIonicAngular } from '@ionic/angular';

import { AppComponent } from './app/app.component';
import { routes } from './app/app.routes';
import { authInterceptor } from './app/core/auth.interceptor';
import { providersNotificheE2E } from './app/core/notifiche-e2e';
import { urlServiceWorker } from './app/core/notifiche-sw';
import { connettivitaInterceptor } from './app/core/offline/connettivita.service';

registerLocaleData(localeIt);

bootstrapApplication(AppComponent, {
  providers: [
    { provide: RouteReuseStrategy, useClass: IonicRouteStrategy },
    { provide: LOCALE_ID, useValue: 'it-IT' },
    // I modali dichiarano i parametri come input() signal: senza setInput Ionic
    // assegnerebbe i componentProps sovrascrivendo i signal ("x is not a function").
    provideIonicAngular({ useSetInputAPI: true }),
    provideRouter(routes, withPreloading(PreloadAllModules), withComponentInputBinding()),
    // Il primo vede anche gli errori del secondo (token non rinnovabile offline = errore di rete).
    provideHttpClient(withInterceptors([connettivitaInterceptor, authInterceptor])),
    // casa-sw.js = ngsw-worker.js di Angular + Firebase Cloud Messaging per le notifiche push.
    provideServiceWorker(urlServiceWorker(), {
      enabled: !isDevMode(),
      registrationStrategy: 'registerWhenStable:30000',
    }),
    // Solo in sviluppo e se un test e2e la richiede: FCM simulato.
    ...providersNotificheE2E(),
  ],
});
