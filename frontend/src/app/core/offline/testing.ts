import type { Provider } from '@angular/core';
import { type Observable, firstValueFrom } from 'rxjs';

import { CacheDatiService, type DatiConOrigine } from './cache-dati.service';

/** Solo per i test: cache che legge sempre dal server e non salva nulla. */
export function provideCacheSoloServer(): Provider {
  return {
    provide: CacheDatiService,
    useValue: {
      leggi: async <T>(_chiave: string, carica: () => Observable<T>): Promise<DatiConOrigine<T>> => ({
        dati: await firstValueFrom(carica()),
        origine: 'server',
        salvatoIl: null,
      }),
    },
  };
}
