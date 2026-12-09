import { Injectable, Injector, computed, inject, signal } from '@angular/core';
import { FirebaseError, initializeApp } from 'firebase/app';
import {
  GoogleAuthProvider,
  type User,
  browserLocalPersistence,
  browserPopupRedirectResolver,
  indexedDBLocalPersistence,
  initializeAuth,
  onAuthStateChanged,
  signInWithPopup,
  signOut,
} from 'firebase/auth';

import { environment } from '../../environments/environment';

import { NotificheService } from './notifiche.service';

/** Codici Firebase che indicano un login annullato dall'utente, non un errore. */
const LOGIN_ANNULLATO = new Set(['auth/popup-closed-by-user', 'auth/cancelled-popup-request', 'auth/user-cancelled']);

export type EsitoLogin = 'ok' | 'annullato';

/**
 * Accesso con Google tramite l'SDK Firebase. La sessione è persistente (IndexedDB,
 * con fallback su localStorage) finché l'utente non esce.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly injector = inject(Injector);
  private readonly auth = initializeAuth(initializeApp(environment.firebase), {
    persistence: [indexedDBLocalPersistence, browserLocalPersistence],
    popupRedirectResolver: browserPopupRedirectResolver,
  });

  /** undefined finché Firebase non ha ripristinato la sessione; null se non autenticato. */
  private readonly _utente = signal<User | null | undefined>(undefined);
  readonly utente = this._utente.asReadonly();
  readonly autenticato = computed(() => !!this._utente());

  /** Si risolve quando lo stato iniziale della sessione è noto. */
  readonly pronto: Promise<void>;

  constructor() {
    this.pronto = new Promise((resolve) => {
      onAuthStateChanged(this.auth, (utente) => {
        this._utente.set(utente);
        resolve();
      });
    });
  }

  async accediConGoogle(): Promise<EsitoLogin> {
    try {
      await signInWithPopup(this.auth, new GoogleAuthProvider());
      return 'ok';
    } catch (errore) {
      if (errore instanceof FirebaseError && LOGIN_ANNULLATO.has(errore.code)) {
        return 'annullato';
      }
      throw errore;
    }
  }

  /**
   * Logout. Prima del signOut toglie il dispositivo dalle notifiche dell'utente: dopo non ci sarebbe
   * più il token Firebase per chiamare l'API. La rimozione non fallisce e non blocca se si è offline.
   */
  async esci(): Promise<void> {
    // Risolta solo qui: NotificheService usa HttpClient, il cui interceptor dipende da AuthService.
    try {
      await this.injector.get(NotificheService).rimuoviPerLogout();
    } catch {
      // L'uscita non dipende dalle notifiche.
    }
    await this.chiudiSessione();
  }

  /** signOut di Firebase (separato per i test). */
  protected async chiudiSessione(): Promise<void> {
    await signOut(this.auth);
  }

  /** ID token corrente (rinnovato automaticamente dall'SDK se scaduto). */
  async idToken(): Promise<string | null> {
    await this.pronto;
    return this.auth.currentUser ? this.auth.currentUser.getIdToken() : null;
  }

  /**
   * Forza il rinnovo del token (dopo un 401). Esito 'rete' se manca la connessione,
   * 'sessione' se la sessione non è più valida e serve un nuovo login.
   */
  async rinnovaToken(): Promise<'ok' | 'rete' | 'sessione'> {
    await this.pronto;
    if (!this.auth.currentUser) {
      return 'sessione';
    }
    try {
      await this.auth.currentUser.getIdToken(true);
      return 'ok';
    } catch (errore) {
      return errore instanceof FirebaseError && errore.code === 'auth/network-request-failed' ? 'rete' : 'sessione';
    }
  }
}
