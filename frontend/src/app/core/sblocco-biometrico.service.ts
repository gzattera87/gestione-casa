import { DestroyRef, Injectable, computed, effect, inject, signal } from '@angular/core';
import { Preferences } from '@capacitor/preferences';

import { AuthService } from './auth.service';
import { CHIAVE_NASCOSTO, CHIAVE_SBLOCCO, cancellaConfigSblocco } from './sblocco-config';
import { creaCredenziale, verificaCredenziale } from './webauthn';

/** Minuti in background dopo i quali l'app si blocca di nuovo (0 = subito). */
export type TimeoutBlocco = 0 | 1 | 5 | 15 | 30;

const TIMEOUT_PREDEFINITO: TimeoutBlocco = 5;

interface ConfigSblocco {
  uid: string;
  credentialId: string;
  attivatoIl: string;
  timeoutMinuti?: TimeoutBlocco;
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
  /** Il prompt biometrico di sistema può nascondere l'app: non è un'uscita. */
  private verificaInCorso = false;
  /** La pagina sta per essere ricaricata o chiusa. */
  private inScaricamento = false;

  /** L'opzione si può offrire su questo dispositivo. */
  readonly disponibile = this._disponibile.asReadonly();
  /** Lo sblocco è attivo per l'utente della sessione corrente. */
  readonly attivo = computed(() => {
    const config = this.config();
    const utente = this.auth.utente();
    return !!config && !!utente && config.uid === utente.uid;
  });
  readonly bloccato = this._bloccato.asReadonly();
  /** Tempo di blocco scelto su questo dispositivo. */
  readonly timeoutMinuti = computed(() => this.config()?.timeoutMinuti ?? TIMEOUT_PREDEFINITO);

  constructor() {
    // Logout, da qualsiasi punto dell'app: lo sblocco si disattiva sul dispositivo.
    effect(() => {
      if (this.auth.utente() === null) {
        this.config.set(null);
        this.rilascia(false);
        void cancellaConfigSblocco();
      }
    });
    const visibilita = () => this.cambioVisibilita();
    // Ricaricando una pagina visibile arriva anche "hidden", dopo "pagehide": non è un passaggio in background.
    const scaricamento = (evento: PageTransitionEvent) => (this.inScaricamento = !evento.persisted);
    document.addEventListener('visibilitychange', visibilita);
    window.addEventListener('pagehide', scaricamento);
    inject(DestroyRef).onDestroy(() => {
      document.removeEventListener('visibilitychange', visibilita);
      window.removeEventListener('pagehide', scaricamento);
    });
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
        // Una ricarica entro il tempo di blocco vale come ritorno dal background.
        const salvato = localStorage.getItem(CHIAVE_NASCOSTO);
        localStorage.removeItem(CHIAVE_NASCOSTO);
        const assenza = salvato === null ? NaN : Date.now() - Number(salvato);
        // Senza uscita registrata (NaN) o con l'orologio spostato indietro si blocca.
        this._bloccato.set(!(assenza >= 0 && assenza <= this.timeoutMs()));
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
    const riuscito = await this.duranteVerifica(() => verificaCredenziale(config.credentialId));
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
      const credentialId = await this.duranteVerifica(() =>
        creaCredenziale(utente.email ?? utente.displayName ?? 'Casa'),
      );
      const config: ConfigSblocco = { uid: utente.uid, credentialId, attivatoIl: new Date().toISOString() };
      await Preferences.set({ key: CHIAVE_SBLOCCO, value: JSON.stringify(config) });
      this.config.set(config);
      return true;
    } catch {
      return false;
    }
  }

  async impostaTimeout(minuti: TimeoutBlocco): Promise<void> {
    const attuale = this.config();
    if (!attuale) {
      return;
    }
    const config: ConfigSblocco = { ...attuale, timeoutMinuti: minuti };
    this.config.set(config);
    await Preferences.set({ key: CHIAVE_SBLOCCO, value: JSON.stringify(config) });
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
    this.dimenticaUscita();
    const inAttesa = this.inAttesa;
    this.inAttesa = [];
    inAttesa.forEach((resolve) => resolve(sbloccato));
  }

  private cambioVisibilita(): void {
    if (this.verificaInCorso || this.inScaricamento) {
      return;
    }
    if (document.visibilityState === 'hidden') {
      // Solo da sbloccata: altrimenti una ricarica salterebbe la verifica.
      if (this.attivo() && !this._bloccato()) {
        this.nascostoIl ??= Date.now();
        // localStorage è sincrono: la pagina può essere scaricata subito dopo.
        if (localStorage.getItem(CHIAVE_NASCOSTO) === null) {
          localStorage.setItem(CHIAVE_NASCOSTO, String(this.nascostoIl));
        }
      }
      return;
    }
    const nascostoIl = this.nascostoIl;
    this.dimenticaUscita();
    if (nascostoIl !== null && Date.now() - nascostoIl > this.timeoutMs()) {
      this.blocca();
    }
  }

  private dimenticaUscita(): void {
    this.nascostoIl = null;
    localStorage.removeItem(CHIAVE_NASCOSTO);
  }

  private timeoutMs(): number {
    return this.timeoutMinuti() * 60_000;
  }

  private async duranteVerifica<T>(verifica: () => Promise<T>): Promise<T> {
    this.verificaInCorso = true;
    try {
      return await verifica();
    } finally {
      this.verificaInCorso = false;
    }
  }
}
