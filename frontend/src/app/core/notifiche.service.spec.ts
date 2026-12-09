import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { Preferences } from '@capacitor/preferences';
import { ToastController } from '@ionic/angular';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';

import { environment } from '../../environments/environment';

import { AbitazioneCorrenteService } from './abitazione-corrente.service';
import {
  CHIAVE_TOKEN,
  CHIAVE_TOKEN_DA_ELIMINARE,
  type MessaggioPush,
  MessaggisticaFirebase,
  NotificheService,
  PiattaformaBrowser,
  VAPID_KEY,
  descriviDispositivo,
} from './notifiche.service';

const URL = `${environment.apiUrl}/api/v1/me/dispositivi`;
const UA_ANDROID =
  'Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36';

describe('NotificheService', () => {
  let http: { post: ReturnType<typeof vi.fn>; get: ReturnType<typeof vi.fn>; delete: ReturnType<typeof vi.fn> };
  let messaggistica: {
    supportata: ReturnType<typeof vi.fn>;
    token: ReturnType<typeof vi.fn>;
    eliminaToken: ReturnType<typeof vi.fn>;
    inPrimoPiano: ReturnType<typeof vi.fn>;
  };
  let browser: {
    contestoSicuro: ReturnType<typeof vi.fn>;
    ios: ReturnType<typeof vi.fn>;
    standalone: ReturnType<typeof vi.fn>;
    permesso: ReturnType<typeof vi.fn>;
    chiediPermesso: ReturnType<typeof vi.fn>;
    registrazioneServiceWorker: ReturnType<typeof vi.fn>;
    messaggiServiceWorker: ReturnType<typeof vi.fn>;
    userAgent: ReturnType<typeof vi.fn>;
  };
  let toast: { create: ReturnType<typeof vi.fn> };
  let router: { navigateByUrl: ReturnType<typeof vi.fn> };
  const registrazione = {} as ServiceWorkerRegistration;

  function crea(vapidKey = 'chiave-vapid'): NotificheService {
    TestBed.configureTestingModule({
      providers: [
        { provide: HttpClient, useValue: http },
        { provide: MessaggisticaFirebase, useValue: messaggistica },
        { provide: PiattaformaBrowser, useValue: browser },
        { provide: VAPID_KEY, useValue: vapidKey },
        { provide: AbitazioneCorrenteService, useValue: { urlApi: (r: string) => `/abitazioni/7/${r}` } },
        { provide: ToastController, useValue: toast },
        { provide: Router, useValue: router },
      ],
    });
    return TestBed.inject(NotificheService);
  }

  /** URL e body delle POST, nell'ordine. */
  const post = (): [string, unknown][] => http.post.mock.calls.map(([url, body]) => [url as string, body]);

  beforeEach(async () => {
    await Preferences.clear();
    http = { post: vi.fn(() => of(null)), get: vi.fn(() => of([])), delete: vi.fn(() => of(null)) };
    messaggistica = {
      supportata: vi.fn().mockResolvedValue(true),
      token: vi.fn().mockResolvedValue('token-1'),
      eliminaToken: vi.fn().mockResolvedValue(undefined),
      inPrimoPiano: vi.fn(),
    };
    browser = {
      contestoSicuro: vi.fn(() => true),
      ios: vi.fn(() => false),
      standalone: vi.fn(() => false),
      permesso: vi.fn(() => 'default'),
      chiediPermesso: vi.fn().mockResolvedValue('granted'),
      registrazioneServiceWorker: vi.fn().mockResolvedValue(registrazione),
      messaggiServiceWorker: vi.fn(),
      userAgent: vi.fn(() => UA_ANDROID),
    };
    toast = { create: vi.fn().mockResolvedValue({ present: vi.fn() }) };
    router = { navigateByUrl: vi.fn() };
  });

  describe('stato iniziale', () => {
    it('senza chiave VAPID le notifiche non sono configurate', async () => {
      const servizio = crea('');
      await servizio.inizializza();
      expect(servizio.stato()).toBe('non-configurate');
      expect(servizio.supportate()).toBe(false);
    });

    it('su iPhone fuori dalla PWA installata chiede di installare l app', async () => {
      browser.ios.mockReturnValue(true);
      const servizio = crea();
      await servizio.inizializza();
      expect(servizio.stato()).toBe('installa-app');
      expect(messaggistica.token).not.toHaveBeenCalled();
    });

    it('su iPhone con la PWA installata si possono attivare', async () => {
      browser.ios.mockReturnValue(true);
      browser.standalone.mockReturnValue(true);
      const servizio = crea();
      await servizio.inizializza();
      expect(servizio.stato()).toBe('disattive');
    });

    it('browser senza supporto push', async () => {
      messaggistica.supportata.mockResolvedValue(false);
      const servizio = crea();
      await servizio.inizializza();
      expect(servizio.stato()).toBe('non-supportate');
    });

    it('permesso bloccato in passato', async () => {
      browser.permesso.mockReturnValue('denied');
      const servizio = crea();
      await servizio.inizializza();
      expect(servizio.stato()).toBe('bloccate');
    });
  });

  describe('attivazione', () => {
    it('con il permesso concesso registra il token con la descrizione del dispositivo', async () => {
      const servizio = crea();
      await servizio.inizializza();

      expect(await servizio.attiva()).toBe('attive');

      expect(messaggistica.token).toHaveBeenCalledWith('chiave-vapid', registrazione);
      expect(post()).toEqual([[URL, { token: 'token-1', piattaforma: 'Web', descrizione: 'Chrome su Android' }]]);
      expect((await Preferences.get({ key: CHIAVE_TOKEN })).value).toBe('token-1');
      expect(servizio.stato()).toBe('attive');
    });

    it('permesso negato: nessuna registrazione e stato bloccate', async () => {
      browser.chiediPermesso.mockResolvedValue('denied');
      const servizio = crea();

      expect(await servizio.attiva()).toBe('permesso-negato');

      expect(http.post).not.toHaveBeenCalled();
      expect(servizio.stato()).toBe('bloccate');
    });

    it('richiesta di permesso chiusa senza scelta: resta disattivo', async () => {
      browser.chiediPermesso.mockResolvedValue('default');
      const servizio = crea();

      expect(await servizio.attiva()).toBe('permesso-negato');
      expect(servizio.stato()).toBe('disattive');
    });

    it('errore del backend: resta disattivo e non salva il token', async () => {
      http.post.mockReturnValue(throwError(() => new Error('rete')));
      const servizio = crea();

      expect(await servizio.attiva()).toBe('errore');
      expect(servizio.stato()).toBe('disattive');
      expect((await Preferences.get({ key: CHIAVE_TOKEN })).value).toBeNull();
    });
  });

  describe('avvio con notifiche attive', () => {
    beforeEach(async () => {
      browser.permesso.mockReturnValue('granted');
      await Preferences.set({ key: CHIAVE_TOKEN, value: 'token-vecchio' });
    });

    it('token cambiato: registra il nuovo e toglie il vecchio', async () => {
      messaggistica.token.mockResolvedValue('token-nuovo');
      const servizio = crea();

      await servizio.inizializza();

      expect(servizio.stato()).toBe('attive');
      expect(post()).toEqual([
        [URL, { token: 'token-nuovo', piattaforma: 'Web', descrizione: 'Chrome su Android' }],
        [`${URL}/rimozione`, { token: 'token-vecchio' }],
      ]);
      expect((await Preferences.get({ key: CHIAVE_TOKEN })).value).toBe('token-nuovo');
    });

    it('token invariato: lo registra di nuovo per rinnovarne l ultimo uso', async () => {
      messaggistica.token.mockResolvedValue('token-vecchio');
      const servizio = crea();

      await servizio.inizializza();

      expect(post()).toEqual([[URL, { token: 'token-vecchio', piattaforma: 'Web', descrizione: 'Chrome su Android' }]]);
    });

    it('offline all avvio: resta attivo e riprova la volta dopo', async () => {
      http.post.mockReturnValue(throwError(() => new Error('rete')));
      const servizio = crea();

      await servizio.inizializza();

      expect(servizio.stato()).toBe('attive');
      expect((await Preferences.get({ key: CHIAVE_TOKEN })).value).toBe('token-vecchio');
    });

    it('messaggio in primo piano: toast con il pulsante Apri verso la pagina della notifica', async () => {
      const servizio = crea();
      await servizio.inizializza();
      const callback = messaggistica.inPrimoPiano.mock.calls[0][0] as (m: MessaggioPush) => void;

      callback({
        titolo: 'Bolletta in scadenza · Casa Milano',
        testo: 'Luce casa: 118,60 €',
        url: '/tabs/bollette?abitazione=7',
      });
      await Promise.resolve();

      const opzioni = toast.create.mock.calls[0][0] as {
        header: string;
        buttons: { text: string; handler: () => void }[];
      };
      expect(opzioni.header).toBe('Bolletta in scadenza · Casa Milano');
      expect(opzioni.buttons[0].text).toBe('Apri');
      opzioni.buttons[0].handler();
      expect(router.navigateByUrl).toHaveBeenCalledWith('/tabs/bollette?abitazione=7');
    });

    it('tocco su una notifica con l app aperta: naviga all URL indicato dal service worker', async () => {
      const servizio = crea();
      await servizio.inizializza();
      const callback = browser.messaggiServiceWorker.mock.calls[0][0] as (dati: unknown) => void;

      callback({ tipo: 'casa-apri', url: '/tabs/bollette?abitazione=7' });

      expect(router.navigateByUrl).toHaveBeenCalledWith('/tabs/bollette?abitazione=7');
    });
  });

  describe('disattivazione e logout', () => {
    beforeEach(async () => {
      browser.permesso.mockReturnValue('granted');
      await Preferences.set({ key: CHIAVE_TOKEN, value: 'token-1' });
    });

    it('disattiva: rimuove dal backend e poi elimina il token FCM', async () => {
      const servizio = crea();
      const ordine: string[] = [];
      http.post.mockImplementation((url: string) => {
        ordine.push(url);
        return of(null);
      });
      messaggistica.eliminaToken.mockImplementation(async () => void ordine.push('deleteToken'));

      await servizio.disattiva();

      expect(ordine).toEqual([`${URL}/rimozione`, 'deleteToken']);
      expect(servizio.stato()).toBe('disattive');
      expect((await Preferences.get({ key: CHIAVE_TOKEN })).value).toBeNull();
    });

    it('logout senza connessione: non fallisce, elimina il token salvato e segna il token FCM da eliminare', async () => {
      http.post.mockReturnValue(throwError(() => new Error('rete')));
      messaggistica.eliminaToken.mockRejectedValue(new Error('rete'));
      const servizio = crea();

      await expect(servizio.rimuoviPerLogout()).resolves.toBeUndefined();

      expect((await Preferences.get({ key: CHIAVE_TOKEN })).value).toBeNull();
      expect((await Preferences.get({ key: CHIAVE_TOKEN_DA_ELIMINARE })).value).toBe('1');
    });

    it('all avvio successivo, di nuovo online, elimina il token rimasto', async () => {
      await Preferences.remove({ key: CHIAVE_TOKEN });
      await Preferences.set({ key: CHIAVE_TOKEN_DA_ELIMINARE, value: '1' });
      const servizio = crea();

      await servizio.inizializza();

      expect(messaggistica.eliminaToken).toHaveBeenCalled();
      expect((await Preferences.get({ key: CHIAVE_TOKEN_DA_ELIMINARE })).value).toBeNull();
    });

    it('logout senza notifiche attive: nessuna chiamata', async () => {
      await Preferences.remove({ key: CHIAVE_TOKEN });
      const servizio = crea();

      await servizio.rimuoviPerLogout();

      expect(http.post).not.toHaveBeenCalled();
      expect(messaggistica.eliminaToken).not.toHaveBeenCalled();
    });
  });
});

describe('descriviDispositivo', () => {
  it.each([
    [UA_ANDROID, 'Chrome su Android'],
    [
      'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1',
      'Safari su iPhone',
    ],
    [
      'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36 Edg/131.0',
      'Edge su Windows',
    ],
    ['qualcosa di sconosciuto', null],
  ])('%s → %s', (ua, atteso) => {
    expect(descriviDispositivo(ua)).toBe(atteso);
  });
});
