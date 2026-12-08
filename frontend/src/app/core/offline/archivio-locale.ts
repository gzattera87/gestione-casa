import { Injectable, InjectionToken, Injector, inject } from '@angular/core';

import { AuthService } from '../auth.service';

/** Dati letti dal server e salvati sul dispositivo: chiave `"{abitazioneId}:{risorsa}"`. */
export const STORE_CACHE = 'cache';
/** Operazioni create offline in attesa di invio: chiave `chiaveClient`, indice su `creatoIl`. */
export const STORE_CODA = 'coda';

export type StoreLocale = typeof STORE_CACHE | typeof STORE_CODA;

const VERSIONE = 1;

/** IndexedDB del browser; nei test un'istanza finta, senza toccare il globale. */
export const INDEXED_DB = new InjectionToken<IDBFactory | undefined>('INDEXED_DB', {
  providedIn: 'root',
  factory: () => globalThis.indexedDB,
});

/** Nome del database di un utente Firebase: ogni account sul dispositivo ha il suo. */
export function nomeDatabase(uid: string): string {
  return `casa-offline-${uid}`;
}

function richiesta<T>(req: IDBRequest<T>): Promise<T> {
  return new Promise((resolve, reject) => {
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error);
  });
}

/**
 * Wrapper Promise minimo su IndexedDB (design D2): un database per utente con gli store
 * `cache` e `coda`. Nessuna dipendenza esterna: bastano poche operazioni chiave/valore.
 */
export class ArchivioLocale {
  private constructor(private readonly db: IDBDatabase) {}

  static apri(uid: string, fabbrica: IDBFactory = indexedDB): Promise<ArchivioLocale> {
    const req = fabbrica.open(nomeDatabase(uid), VERSIONE);
    req.onupgradeneeded = () => {
      const db = req.result;
      if (!db.objectStoreNames.contains(STORE_CACHE)) {
        db.createObjectStore(STORE_CACHE);
      }
      if (!db.objectStoreNames.contains(STORE_CODA)) {
        db.createObjectStore(STORE_CODA, { keyPath: 'chiaveClient' }).createIndex('creatoIl', 'creatoIl');
      }
    };
    return richiesta(req).then((db) => {
      // Un'altra scheda elimina il database (logout): si chiude per non bloccarla.
      db.onversionchange = () => db.close();
      return new ArchivioLocale(db);
    });
  }

  /** Elimina il database dell'utente (logout confermato). */
  static async elimina(uid: string, fabbrica: IDBFactory = indexedDB): Promise<void> {
    await richiesta(fabbrica.deleteDatabase(nomeDatabase(uid)));
  }

  leggi<T>(store: StoreLocale, chiave: string): Promise<T | undefined> {
    return richiesta(this.store(store, 'readonly').get(chiave) as IDBRequest<T | undefined>);
  }

  /** Nello store `coda` la chiave è nel valore (keyPath): `chiave` va omessa. */
  async scrivi(store: StoreLocale, valore: unknown, chiave?: string): Promise<void> {
    await richiesta(this.store(store, 'readwrite').put(valore, chiave));
  }

  async cancella(store: StoreLocale, chiave: string): Promise<void> {
    await richiesta(this.store(store, 'readwrite').delete(chiave));
  }

  /** Tutti i valori dello store; per la coda in ordine di `creatoIl`. */
  tutti<T>(store: StoreLocale): Promise<T[]> {
    const s = this.store(store, 'readonly');
    const sorgente = store === STORE_CODA ? s.index('creatoIl') : s;
    return richiesta(sorgente.getAll() as IDBRequest<T[]>);
  }

  chiavi(store: StoreLocale): Promise<string[]> {
    return richiesta(this.store(store, 'readonly').getAllKeys()) as Promise<string[]>;
  }

  chiudi(): void {
    this.db.close();
  }

  private store(nome: StoreLocale, modo: IDBTransactionMode): IDBObjectStore {
    return this.db.transaction(nome, modo).objectStore(nome);
  }
}

/**
 * Archivio dell'utente autenticato: aperto alla prima richiesta, riaperto quando cambia
 * l'utente, chiuso al logout. Senza utente (o senza IndexedDB) restituisce null.
 */
@Injectable({ providedIn: 'root' })
export class ArchivioUtenteService {
  // AuthService si ottiene al primo uso: chi non legge l'archivio non inizializza Firebase.
  private readonly injector = inject(Injector);
  private readonly fabbrica = inject(INDEXED_DB);
  private aperto: { uid: string; archivio: Promise<ArchivioLocale> } | null = null;

  private get auth(): AuthService {
    return this.injector.get(AuthService);
  }

  /** L'archivio è dell'utente corrente: con un altro utente si chiude e si apre il suo. */
  async archivio(): Promise<ArchivioLocale | null> {
    await this.auth.pronto;
    const uid = this.auth.utente()?.uid;
    if (!uid || !this.fabbrica) {
      this.chiudi();
      return null;
    }
    if (this.aperto?.uid !== uid) {
      this.chiudi();
      const archivio = ArchivioLocale.apri(uid, this.fabbrica);
      this.aperto = { uid, archivio };
      archivio.catch(() => {
        if (this.aperto?.archivio === archivio) {
          this.aperto = null;
        }
      });
    }
    return this.aperto.archivio;
  }

  /** Elimina cache e coda dell'utente corrente dal dispositivo (logout confermato). */
  async eliminaDatiUtente(): Promise<void> {
    const uid = this.auth.utente()?.uid;
    this.chiudi();
    if (uid && this.fabbrica) {
      await ArchivioLocale.elimina(uid, this.fabbrica);
    }
  }

  private chiudi(): void {
    const aperto = this.aperto;
    this.aperto = null;
    void aperto?.archivio.then((a) => a.chiudi()).catch(() => undefined);
  }
}
