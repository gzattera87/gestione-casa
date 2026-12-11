import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Preferences } from '@capacitor/preferences';
import { vi } from 'vitest';

import { AuthService } from './auth.service';
import { SbloccoBiometricoService, type TimeoutBlocco, eDispositivoMobile } from './sblocco-biometrico.service';
import { CHIAVE_NASCOSTO, CHIAVE_SBLOCCO, cancellaConfigSblocco } from './sblocco-config';
import { aBase64Url } from './webauthn';

const ID = new Uint8Array([7, 7, 7]);
const UA_ANDROID = 'Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 Chrome/130 Mobile Safari/537.36';
const UA_DESKTOP = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/130 Safari/537.36';

function asserzione(flag = 0x05): unknown {
  const authData = new Uint8Array(37);
  authData[32] = flag;
  return { rawId: ID.buffer, response: { authenticatorData: authData.buffer } };
}

describe('SbloccoBiometricoService', () => {
  const utente = signal<{ uid: string; email: string; displayName: string | null } | null | undefined>(undefined);
  let create: ReturnType<typeof vi.fn>;
  let get: ReturnType<typeof vi.fn>;
  let piattaformaDisponibile: boolean;
  const authEsci = vi.fn(async () => utente.set(null));

  function imposta(opzioni: { userAgent?: string; sicuro?: boolean } = {}): SbloccoBiometricoService {
    Object.defineProperty(navigator, 'userAgent', { value: opzioni.userAgent ?? UA_ANDROID, configurable: true });
    Object.defineProperty(globalThis, 'isSecureContext', { value: opzioni.sicuro ?? true, configurable: true });
    TestBed.configureTestingModule({
      providers: [{ provide: AuthService, useValue: { pronto: Promise.resolve(), utente, esci: authEsci } }],
    });
    return TestBed.inject(SbloccoBiometricoService);
  }

  async function salvaConfig(uid: string, timeoutMinuti?: TimeoutBlocco): Promise<void> {
    await Preferences.set({
      key: CHIAVE_SBLOCCO,
      value: JSON.stringify({ uid, credentialId: aBase64Url(ID), attivatoIl: '2026-12-08T00:00:00Z', timeoutMinuti }),
    });
  }

  beforeEach(async () => {
    await Preferences.clear();
    localStorage.removeItem(CHIAVE_NASCOSTO);
    utente.set({ uid: 'uid-mario', email: 'mario@example.com', displayName: 'Mario' });
    piattaformaDisponibile = true;
    create = vi.fn();
    get = vi.fn();
    Object.defineProperty(navigator, 'credentials', { value: { create, get }, configurable: true });
    Object.defineProperty(globalThis, 'PublicKeyCredential', {
      value: { isUserVerifyingPlatformAuthenticatorAvailable: () => Promise.resolve(piattaformaDisponibile) },
      configurable: true,
      writable: true,
    });
  });

  afterEach(() => vi.useRealTimers());

  describe('rilevamento dispositivo mobile', () => {
    it('riconosce Android, iPhone e iPadOS', () => {
      expect(eDispositivoMobile({ userAgent: UA_ANDROID, platform: 'Linux', maxTouchPoints: 5 })).toBe(true);
      expect(eDispositivoMobile({ userAgent: 'iPhone', platform: 'iPhone', maxTouchPoints: 5 })).toBe(true);
      expect(eDispositivoMobile({ userAgent: 'Macintosh', platform: 'MacIntel', maxTouchPoints: 5 })).toBe(true);
      expect(eDispositivoMobile({ userAgent: UA_DESKTOP, platform: 'Win32', maxTouchPoints: 0 })).toBe(false);
    });
  });

  describe('disponibilità', () => {
    it('disponibile su smartphone con biometria', async () => {
      const s = imposta();
      await s.inizializza();
      expect(s.disponibile()).toBe(true);
    });

    it('non disponibile su desktop', async () => {
      const s = imposta({ userAgent: UA_DESKTOP });
      await s.inizializza();
      expect(s.disponibile()).toBe(false);
    });

    it('non disponibile fuori da un contesto sicuro', async () => {
      const s = imposta({ sicuro: false });
      await s.inizializza();
      expect(s.disponibile()).toBe(false);
    });

    it('non disponibile senza autenticatore di piattaforma', async () => {
      piattaformaDisponibile = false;
      const s = imposta();
      await s.inizializza();
      expect(s.disponibile()).toBe(false);
    });
  });

  describe('attivazione', () => {
    it('riuscita: salva la configurazione legata all uid', async () => {
      create.mockResolvedValue({ rawId: ID.buffer });
      const s = imposta();
      await s.inizializza();

      expect(await s.attiva()).toBe(true);

      expect(s.attivo()).toBe(true);
      const { value } = await Preferences.get({ key: CHIAVE_SBLOCCO });
      expect(JSON.parse(value!)).toMatchObject({ uid: 'uid-mario', credentialId: aBase64Url(ID) });
    });

    it('annullata: resta disattivato', async () => {
      create.mockRejectedValue(new DOMException('annullato', 'NotAllowedError'));
      const s = imposta();
      await s.inizializza();

      expect(await s.attiva()).toBe(false);

      expect(s.attivo()).toBe(false);
      expect((await Preferences.get({ key: CHIAVE_SBLOCCO })).value).toBeNull();
    });
  });

  describe('tempo di blocco', () => {
    it('configurazione senza il campo: 5 minuti', async () => {
      await salvaConfig('uid-mario');
      const s = imposta();
      await s.inizializza();
      expect(s.timeoutMinuti()).toBe(5);
    });

    it('la scelta resta salvata anche per una nuova istanza', async () => {
      await salvaConfig('uid-mario');
      const prima = imposta();
      await prima.inizializza();
      await prima.impostaTimeout(15);
      expect(prima.timeoutMinuti()).toBe(15);

      TestBed.resetTestingModule();
      const dopo = imposta();
      await dopo.inizializza();
      expect(dopo.timeoutMinuti()).toBe(15);
    });
  });

  describe('ricarica dopo un uscita in background', () => {
    async function avvia(assenzaMs: number, timeout?: TimeoutBlocco): Promise<SbloccoBiometricoService> {
      await salvaConfig('uid-mario', timeout);
      localStorage.setItem(CHIAVE_NASCOSTO, String(Date.now() - assenzaMs));
      const s = imposta();
      await s.inizializza();
      return s;
    }

    it('entro il tempo di blocco parte sbloccata e consuma l uscita', async () => {
      const s = await avvia(2 * 60_000);
      expect(s.bloccato()).toBe(false);
      expect(await s.attendiSblocco()).toBe(true);
      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBeNull();
    });

    it('oltre il tempo di blocco parte bloccata e consuma l uscita', async () => {
      const s = await avvia(6 * 60_000);
      expect(s.bloccato()).toBe(true);
      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBeNull();
    });

    it('usa il tempo di blocco scelto', async () => {
      const s = await avvia(10 * 60_000, 15);
      expect(s.bloccato()).toBe(false);
    });

    it('con l orologio spostato indietro parte bloccata', async () => {
      const s = await avvia(-60_000);
      expect(s.bloccato()).toBe(true);
    });

    it('la pulizia della configurazione rimuove l uscita', async () => {
      localStorage.setItem(CHIAVE_NASCOSTO, String(Date.now()));
      await cancellaConfigSblocco();
      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBeNull();
    });
  });

  describe('avvio', () => {
    it('con sblocco attivo parte bloccato e attende la biometria', async () => {
      await salvaConfig('uid-mario');
      get.mockResolvedValue(asserzione());
      const s = imposta();

      let esito: boolean | undefined;
      void s.attendiSblocco().then((v) => (esito = v));
      await s.inizializza();
      await Promise.resolve();
      expect(s.bloccato()).toBe(true);
      expect(esito).toBeUndefined();

      expect(await s.sblocca()).toBe(true);
      await Promise.resolve();
      expect(s.bloccato()).toBe(false);
      expect(esito).toBe(true);
    });

    it('verifica fallita: resta bloccato', async () => {
      await salvaConfig('uid-mario');
      get.mockRejectedValue(new DOMException('annullato', 'NotAllowedError'));
      const s = imposta();
      await s.inizializza();

      expect(await s.sblocca()).toBe(false);
      expect(s.bloccato()).toBe(true);
    });

    it('configurazione di un altro uid ignorata', async () => {
      await salvaConfig('uid-altro');
      const s = imposta();

      expect(await s.attendiSblocco()).toBe(true);
      expect(s.attivo()).toBe(false);
      expect(s.bloccato()).toBe(false);
    });

    it('senza sblocco attivo passa subito', async () => {
      const s = imposta();
      expect(await s.attendiSblocco()).toBe(true);
    });

    it('logout durante il blocco: chi attende riceve false', async () => {
      await salvaConfig('uid-mario');
      const s = imposta();
      const attesa = s.attendiSblocco();
      await s.inizializza();

      utente.set(null);
      TestBed.tick();

      expect(await attesa).toBe(false);
      expect(s.attivo()).toBe(false);
    });

    it('il logout cancella la configurazione dal dispositivo', async () => {
      await salvaConfig('uid-mario');
      const s = imposta();
      await s.inizializza();

      utente.set(null);
      TestBed.tick();
      await vi.waitFor(async () => expect((await Preferences.get({ key: CHIAVE_SBLOCCO })).value).toBeNull());

      utente.set({ uid: 'uid-mario', email: 'mario@example.com', displayName: 'Mario' });
      expect(s.attivo()).toBe(false);
    });
  });

  it('esci dalla schermata di sblocco: logout, configurazione rimossa, chi attende riceve false', async () => {
    await salvaConfig('uid-mario');
    const s = imposta();
    const attesa = s.attendiSblocco();
    await s.inizializza();

    await s.esci();

    expect(authEsci).toHaveBeenCalled();
    expect(await attesa).toBe(false);
    expect(s.bloccato()).toBe(false);
    expect((await Preferences.get({ key: CHIAVE_SBLOCCO })).value).toBeNull();
  });

  it('disattiva rimuove la configurazione e sblocca', async () => {
    await salvaConfig('uid-mario');
    const s = imposta();
    await s.inizializza();

    await s.disattiva();

    expect(s.attivo()).toBe(false);
    expect(s.bloccato()).toBe(false);
    expect((await Preferences.get({ key: CHIAVE_SBLOCCO })).value).toBeNull();
  });

  describe('ritorno dal background', () => {
    let visibilita: DocumentVisibilityState;

    function cambia(stato: DocumentVisibilityState): void {
      visibilita = stato;
      document.dispatchEvent(new Event('visibilitychange'));
    }

    beforeEach(() => {
      visibilita = 'visible';
      Object.defineProperty(document, 'visibilityState', { get: () => visibilita, configurable: true });
    });

    async function sbloccato(timeout?: TimeoutBlocco): Promise<SbloccoBiometricoService> {
      await salvaConfig('uid-mario', timeout);
      get.mockResolvedValue(asserzione());
      const s = imposta();
      await s.inizializza();
      await s.sblocca();
      vi.useFakeTimers();
      return s;
    }

    function assenza(ms: number): void {
      cambia('hidden');
      vi.advanceTimersByTime(ms);
      cambia('visible');
    }

    it('con il predefinito, dopo 4 minuti non si blocca', async () => {
      const s = await sbloccato();
      assenza(4 * 60_000);
      expect(s.bloccato()).toBe(false);
    });

    it('con il predefinito, dopo 6 minuti si blocca', async () => {
      const s = await sbloccato();
      assenza(6 * 60_000);
      expect(s.bloccato()).toBe(true);
    });

    it('con "Subito" qualsiasi assenza blocca', async () => {
      const s = await sbloccato(0);
      assenza(1);
      expect(s.bloccato()).toBe(true);
    });

    it('con 15 minuti si blocca solo oltre i 15 minuti', async () => {
      const s = await sbloccato(15);
      assenza(14 * 60_000);
      expect(s.bloccato()).toBe(false);
      assenza(16 * 60_000);
      expect(s.bloccato()).toBe(true);
    });

    it('salva il primo istante di uscita e lo rimuove al ritorno', async () => {
      const s = await sbloccato();
      const uscita = String(Date.now());
      cambia('hidden');
      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBe(uscita);

      vi.advanceTimersByTime(1_000);
      cambia('hidden');
      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBe(uscita);

      cambia('visible');
      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBeNull();
      expect(s.bloccato()).toBe(false);
    });

    it('l hidden di una ricarica a pagina visibile non conta come uscita', async () => {
      await sbloccato();

      window.dispatchEvent(new PageTransitionEvent('pagehide', { persisted: false }));
      cambia('hidden');

      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBeNull();
    });

    it('da bloccata non registra l uscita: una ricarica non salta la verifica', async () => {
      await salvaConfig('uid-mario');
      const s = imposta();
      await s.inizializza();

      cambia('hidden');

      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBeNull();
    });

    it('il prompt di sistema durante lo sblocco non conta come uscita', async () => {
      await salvaConfig('uid-mario', 0);
      get.mockImplementation(async () => {
        cambia('hidden');
        cambia('visible');
        return asserzione();
      });
      const s = imposta();
      await s.inizializza();

      expect(await s.sblocca()).toBe(true);

      expect(s.bloccato()).toBe(false);
      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBeNull();
    });

    it('senza sblocco attivo non si blocca mai', async () => {
      const s = imposta();
      await s.inizializza();
      vi.useFakeTimers();
      assenza(60 * 60_000);
      expect(s.bloccato()).toBe(false);
      expect(localStorage.getItem(CHIAVE_NASCOSTO)).toBeNull();
    });
  });
});
