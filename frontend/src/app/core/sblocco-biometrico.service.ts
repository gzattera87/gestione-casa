import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { Preferences } from '@capacitor/preferences';

import { AuthService } from './auth.service';
import { CHIAVE_SBLOCCO, cancellaConfigSblocco } from './sblocco-config';
import { creaCredenziale, verificaCredenziale } from './webauthn';

/** Dopo quanto tempo in background l'app si blocca di nuovo. */
export const SOGLIA_BACKGROUND_MS = 60_000;

interface ConfigSblocco {
  uid: string;
  credentialId: string;
  attivatoIl: string;
}

type NavigatorMobile = Pick<Navigator, 'userAgent' | 'platform' | 'maxTouchPoints'> & {
  userAgentData?: { mobile?: boolean };
};

/** Euristica: smartphone o tablet (incluso iPadOS, che si presenta come Mac). */
export function eDispositivoMobile(nav: NavigatorMobile = navigator): boolean {
  if (nav.userAgentData?.mobile) {
    return true;
  }
  if (/Android|iPhone|iPad|iPod/i.test(nav.userAgent)) {
    return true;
  }
  return nav.platform === 'MacIntel' && nav.maxTouchPoints > 1;
}

async function biometriaDisponibile(): Promise<boolean> {
  if (!globalThis.isSecureContext || typeof PublicKeyCredential === 'undefined' || !eDispositivoMobile()) {
    return false;
  }
  try {
    return await PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable();
  } catch {
    return false;
  }
}

/**
 * Blocco locale dell'app sbloccabile con impronta o Face ID (WebAuthn). Non
 * sostituisce il login Google: protegge l'interfaccia di una sessione già attiva.
 * Uso e limiti: docs/sblocco-biometrico.md.
 */
@Injectable({ providedIn: 'root' })
export class SbloccoBiometricoService {
  private readonly auth = inject(AuthService);

  private readonly config = signal<ConfigSblocco | null>(null);
  private readonly _disponibile = signal(false);
  private readonly _bloccato = signal(false);
  private inizializzazione: Promise<void> | null = null;
  private inAttesa: ((sbloccato: boolean) => void)[] = [];
  private nascostoIl: number | null = null;

  /** L'opzione si può offrire su questo dispositivo. */
  readonly disponibile = this._disponibile.asReadonly();
  /** Lo sblocco è attivo per l'utente della sessione corrente. */
  readonly attivo = computed(() => {
    const config = this.config();
    const utente = this.auth.utente();
    return !!config && !!utente && config.uid === utente.uid;
  });
  readonly bloccato = this._bloccato.asReadonly();

  constructor() {
    // Logout, da qualsiasi punto dell'app: lo sblocco si disattiva sul dispositivo.
    effect(() => {
      if (this.auth.utente() === null) {
        this.config.set(null);
        this.rilascia(false);
        void cancellaConfigSblocco();
      }
    });
    document.addEventListener('visibilitychange', () => this.cambioVisibilita());
  }

  /** Legge configurazione e disponibilità una volta; all'avvio l'app parte bloccata se serve. */
  inizializza(): Promise<void> {
    this.inizializzazione ??= (async () => {
      await this.auth.pronto;
      const [{ value }, disponibile] = await Promise.all([
        Preferences.get({ key: CHIAVE_SBLOCCO }),
        biometriaDisponibile(),
      ]);
      this._disponibile.set(disponibile);
      this.config.set(value ? (JSON.parse(value) as ConfigSblocco) : null);
      if (this.attivo()) {
        this._bloccato.set(true);
      }
    })();
    return this.inizializzazione;
  }

  /**
   * Si risolve quando l'app è sbloccata: subito se lo sblocco non è attivo.
   * Restituisce false se nel frattempo l'utente è uscito.
   */
  async attendiSblocco(): Promise<boolean> {
    await this.inizializza();
    if (!this._bloccato()) {
      return true;
    }
    return new Promise((resolve) => this.inAttesa.push(resolve));
  }

  /** Chiede la biometria; true se riuscita (e l'app si sblocca). */
  async sblocca(): Promise<boolean> {
    const config = this.config();
    if (!config || !this.attivo()) {
      this.rilascia(true);
      return true;
    }
    const riuscito = await verificaCredenziale(config.credentialId);
    if (riuscito) {
      this.rilascia(true);
    }
    return riuscito;
  }

  blocca(): void {
    if (this.attivo()) {
      this._bloccato.set(true);
    }
  }

  /** Registra la credenziale (il sistema chiede la biometria); false se annullata o fallita. */
  async attiva(): Promise<boolean> {
    const utente = this.auth.utente();
    if (!utente) {
      return false;
    }
    try {
      const credentialId = await creaCredenziale(utente.email ?? utente.displayName ?? 'Casa');
      const config: ConfigSblocco = { uid: utente.uid, credentialId, attivatoIl: new Date().toISOString() };
      await Preferences.set({ key: CHIAVE_SBLOCCO, value: JSON.stringify(config) });
      this.config.set(config);
      return true;
    } catch {
      return false;
    }
  }

  async disattiva(): Promise<void> {
    await cancellaConfigSblocco();
    this.config.set(null);
    this.rilascia(true);
  }

  /** "Esci e accedi con Google" dalla schermata di sblocco: logout e sblocco disattivato. */
  async esci(): Promise<void> {
    await this.auth.esci();
    await cancellaConfigSblocco();
    this.config.set(null);
    this.rilascia(false);
  }

  private rilascia(sbloccato: boolean): void {
    this._bloccato.set(false);
    this.nascostoIl = null;
    const inAttesa = this.inAttesa;
    this.inAttesa = [];
    inAttesa.forEach((resolve) => resolve(sbloccato));
  }

  private cambioVisibilita(): void {
    if (document.visibilityState === 'hidden') {
      this.nascostoIl ??= Date.now();
      return;
    }
    const nascostoIl = this.nascostoIl;
    this.nascostoIl = null;
    if (nascostoIl !== null && Date.now() - nascostoIl > SOGLIA_BACKGROUND_MS) {
      this.blocca();
    }
  }
}
