import { HttpClient } from '@angular/common/http';
import { Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Preferences } from '@capacitor/preferences';
import { ToastController } from '@ionic/angular';
import { getApp, getApps, initializeApp } from 'firebase/app';
import { deleteToken, getMessaging, getToken, isSupported, onMessage } from 'firebase/messaging';
import { firstValueFrom, timeout } from 'rxjs';

import { environment } from '../../environments/environment';

import { AbitazioneCorrenteService } from './abitazione-corrente.service';
import type { DispositivoNotifiche, EsitoProva, PreferenzeNotifiche } from './modelli';

/** Chiave in Preferences del token FCM registrato da questo dispositivo. */
export const CHIAVE_TOKEN = 'notifiche.token';
/** Presente se al logout non è stato possibile eliminare il token (es. offline): si riprova all'avvio. */
export const CHIAVE_TOKEN_DA_ELIMINARE = 'notifiche.tokenDaEliminare';

/** Oltre questo tempo le chiamate di rimozione si abbandonano: il logout non deve restare appeso. */
const ATTESA_MASSIMA_MS = 4000;

/** Chiave pubblica Web Push (VAPID); vuota = notifiche non configurate. */
export const VAPID_KEY = new InjectionToken<string>('VAPID_KEY', {
  providedIn: 'root',
  factory: () => environment.vapidKey,
});

/**
 * - `verifica`: stato non ancora calcolato;
 * - `non-configurate`: manca la chiave VAPID nell'ambiente;
 * - `non-supportate`: browser senza push (o contesto non sicuro);
 * - `installa-app`: iPhone/iPad fuori dalla PWA installata;
 * - `bloccate`: permesso negato nelle impostazioni del browser;
 * - `disattive` / `attive`: questo dispositivo è (o non è) registrato.
 */
export type StatoNotifiche =
  'verifica' | 'non-configurate' | 'non-supportate' | 'installa-app' | 'bloccate' | 'disattive' | 'attive';

export type EsitoAttivazione = 'attive' | 'permesso-negato' | 'errore';

export interface MessaggioPush {
  titolo: string;
  testo: string;
  url: string | null;
}

/** Firebase Cloud Messaging (firebase/messaging), sostituibile nei test. */
@Injectable({ providedIn: 'root' })
export class MessaggisticaFirebase {
  supportata(): Promise<boolean> {
    return isSupported().catch(() => false);
  }

  token(vapidKey: string, serviceWorkerRegistration: ServiceWorkerRegistration): Promise<string> {
    return getToken(this.messaging(), { vapidKey, serviceWorkerRegistration });
  }

  async eliminaToken(): Promise<void> {
    await deleteToken(this.messaging());
  }

  /** Messaggi ricevuti con l'app in primo piano (in background li mostra il service worker). */
  inPrimoPiano(callback: (messaggio: MessaggioPush) => void): void {
    onMessage(this.messaging(), ({ data }) => {
      if (data?.['titolo']) {
        callback({ titolo: data['titolo'], testo: data['testo'] ?? '', url: data['url'] ?? null });
      }
    });
  }

  private messaging(): ReturnType<typeof getMessaging> {
    // Di solito l'app predefinita è già inizializzata da AuthService.
    return getMessaging(getApps().length > 0 ? getApp() : initializeApp(environment.firebase));
  }
}

/** API del browser usate dalle notifiche, sostituibili nei test. */
@Injectable({ providedIn: 'root' })
export class PiattaformaBrowser {
  contestoSicuro(): boolean {
    return window.isSecureContext;
  }

  /** iPhone/iPad (anche iPadOS che si presenta come Mac). */
  ios(): boolean {
    const ua = navigator.userAgent;
    return /iPad|iPhone|iPod/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1);
  }

  /** App installata sulla schermata Home (su iOS è l'unico modo per ricevere le push). */
  standalone(): boolean {
    return (
      window.matchMedia('(display-mode: standalone)').matches ||
      (navigator as Navigator & { standalone?: boolean }).standalone === true
    );
  }

  permesso(): NotificationPermission | null {
    return 'Notification' in window ? Notification.permission : null;
  }

  chiediPermesso(): Promise<NotificationPermission> {
    return Notification.requestPermission();
  }

  async registrazioneServiceWorker(): Promise<ServiceWorkerRegistration | undefined> {
    return 'serviceWorker' in navigator ? navigator.serviceWorker.getRegistration() : undefined;
  }

  /** Messaggi del service worker (es. tocco su una notifica con l'app già aperta). */
  messaggiServiceWorker(callback: (dati: unknown) => void): void {
    if ('serviceWorker' in navigator) {
      navigator.serviceWorker.addEventListener('message', (evento) => callback(evento.data));
    }
  }

  userAgent(): string {
    return navigator.userAgent;
  }
}

/** "Chrome su Android", "Safari su iPhone"... dallo user agent; null se non riconoscibile. */
export function descriviDispositivo(ua: string): string | null {
  const browser = /SamsungBrowser/.test(ua)
    ? 'Samsung Internet'
    : /Edg\//.test(ua)
      ? 'Edge'
      : /Firefox|FxiOS/.test(ua)
        ? 'Firefox'
        : /Chrome|CriOS/.test(ua)
          ? 'Chrome'
          : /Safari/.test(ua)
            ? 'Safari'
            : null;
  const sistema = /Android/.test(ua)
    ? 'Android'
    : /iPhone|iPod/.test(ua)
      ? 'iPhone'
      : /iPad/.test(ua)
        ? 'iPad'
        : /Windows/.test(ua)
          ? 'Windows'
          : /Macintosh/.test(ua)
            ? 'Mac'
            : /Linux/.test(ua)
              ? 'Linux'
              : null;
  if (browser && sistema) {
    return `${browser} su ${sistema}`;
  }
  return browser ?? sistema;
}

/**
 * Notifiche push dei promemoria: attivazione sul dispositivo (permesso → token FCM → registrazione
 * nel backend), rinnovo del token all'avvio, disattivazione e rimozione al logout, messaggi in
 * primo piano e apertura dalla notifica. Il token è dell'utente, non dell'abitazione.
 */
@Injectable({ providedIn: 'root' })
export class NotificheService {
  private readonly http = inject(HttpClient);
  private readonly messaggistica = inject(MessaggisticaFirebase);
  private readonly browser = inject(PiattaformaBrowser);
  private readonly vapidKey = inject(VAPID_KEY);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastController);
  private readonly urlDispositivi = `${environment.apiUrl}/api/v1/me/dispositivi`;

  private readonly _stato = signal<StatoNotifiche>('verifica');
  readonly stato = this._stato.asReadonly();
  /** Il dispositivo può ricevere notifiche (attive o attivabili). */
  readonly supportate = computed(() => ['bloccate', 'disattive', 'attive'].includes(this._stato()));

  private avvio: Promise<void> | null = null;
  private ascoltoAvviato = false;

  /** All'ingresso nell'area autenticata (una volta per sessione): stato, rinnovo del token, messaggi. */
  inizializza(): Promise<void> {
    this.avvio ??= this.avvia();
    return this.avvio;
  }

  /** Va chiamata da un gesto dell'utente: il permesso del sistema si chiede solo così. */
  async attiva(): Promise<EsitoAttivazione> {
    const permesso = await this.browser.chiediPermesso();
    if (permesso !== 'granted') {
      this._stato.set(permesso === 'denied' ? 'bloccate' : 'disattive');
      return 'permesso-negato';
    }
    try {
      await this.registra(await this.ottieniToken());
      // Il token è stato appena assegnato a questo utente: non va più eliminato all'avvio.
      await Preferences.remove({ key: CHIAVE_TOKEN_DA_ELIMINARE });
      this._stato.set('attive');
      this.ascolta();
      return 'attive';
    } catch {
      this._stato.set('disattive');
      return 'errore';
    }
  }

  async disattiva(): Promise<void> {
    await this.rimuovi();
    this._stato.set(this.browser.permesso() === 'denied' ? 'bloccate' : 'disattive');
  }

  /**
   * Prima del signOut (dopo non ci sarebbe più il token Firebase per chiamare l'API). Non fallisce
   * e non resta appesa: offline il token è comunque eliminato dal dispositivo appena possibile, e il
   * backend toglie il dispositivo quando FCM lo rifiuta.
   */
  async rimuoviPerLogout(): Promise<void> {
    try {
      if (await this.tokenSalvato()) {
        await this.rimuovi();
      }
    } catch {
      // Il logout procede comunque.
    }
    this.avvio = null;
    this._stato.set('verifica');
  }

  inviaProva(): Promise<EsitoProva> {
    return firstValueFrom(this.http.post<EsitoProva>(`${this.urlDispositivi}/prova`, null));
  }

  dispositivi(): Promise<DispositivoNotifiche[]> {
    return firstValueFrom(this.http.get<DispositivoNotifiche[]>(this.urlDispositivi));
  }

  async eliminaDispositivo(id: number): Promise<void> {
    await firstValueFrom(this.http.delete(`${this.urlDispositivi}/${id}`));
  }

  /** Preferenze del membro corrente per l'abitazione corrente. */
  preferenze(): Promise<PreferenzeNotifiche> {
    return firstValueFrom(this.http.get<PreferenzeNotifiche>(this.abitazioneCorrente.urlApi('notifiche/preferenze')));
  }

  salvaPreferenze(preferenze: PreferenzeNotifiche): Promise<PreferenzeNotifiche> {
    return firstValueFrom(
      this.http.put<PreferenzeNotifiche>(this.abitazioneCorrente.urlApi('notifiche/preferenze'), preferenze),
    );
  }

  private async avvia(): Promise<void> {
    const stato = await this.calcolaStato();
    this._stato.set(stato);
    if (!this.supportate()) {
      return;
    }
    await this.eliminaTokenInSospeso();
    if (stato === 'attive') {
      this.ascolta();
      await this.rinnova();
    }
  }

  private async calcolaStato(): Promise<StatoNotifiche> {
    if (!this.vapidKey) {
      return 'non-configurate';
    }
    if (this.browser.ios() && !this.browser.standalone()) {
      return 'installa-app';
    }
    if (!this.browser.contestoSicuro() || !(await this.messaggistica.supportata())) {
      return 'non-supportate';
    }
    const permesso = this.browser.permesso();
    if (permesso === 'denied') {
      return 'bloccate';
    }
    return permesso === 'granted' && (await this.tokenSalvato()) ? 'attive' : 'disattive';
  }

  /**
   * Il token FCM può cambiare nel tempo: all'avvio si rilegge e si registra di nuovo (aggiorna anche
   * l'ultimo uso, così il backend non lo considera abbandonato). Offline si riproverà al prossimo avvio.
   */
  private async rinnova(): Promise<void> {
    try {
      const precedente = await this.tokenSalvato();
      const token = await this.ottieniToken();
      await this.registra(token);
      if (precedente && precedente !== token) {
        await this.rimuoviDalBackend(precedente);
      }
    } catch {
      // Riprova al prossimo avvio.
    }
  }

  private async ottieniToken(): Promise<string> {
    const registrazione = await this.browser.registrazioneServiceWorker();
    if (!registrazione) {
      throw new Error('Service worker non registrato.');
    }
    return this.messaggistica.token(this.vapidKey, registrazione);
  }

  private async registra(token: string): Promise<void> {
    const descrizione = descriviDispositivo(this.browser.userAgent());
    await firstValueFrom(this.http.post(this.urlDispositivi, { token, piattaforma: 'Web', descrizione }));
    await Preferences.set({ key: CHIAVE_TOKEN, value: token });
  }

  /** Backend (se raggiungibile) e poi FCM: in quest'ordine, finché c'è la sessione. */
  private async rimuovi(): Promise<void> {
    const token = await this.tokenSalvato();
    if (token) {
      await this.rimuoviDalBackend(token);
    }
    try {
      await conAttesaMassima(this.messaggistica.eliminaToken());
      await Preferences.remove({ key: CHIAVE_TOKEN_DA_ELIMINARE });
    } catch {
      await Preferences.set({ key: CHIAVE_TOKEN_DA_ELIMINARE, value: '1' });
    }
    await Preferences.remove({ key: CHIAVE_TOKEN });
  }

  private async rimuoviDalBackend(token: string): Promise<void> {
    try {
      await firstValueFrom(
        this.http.post(`${this.urlDispositivi}/rimozione`, { token }).pipe(timeout(ATTESA_MASSIMA_MS)),
      );
    } catch {
      // Offline o errore: quando FCM rifiuterà il token il backend lo eliminerà.
    }
  }

  private async eliminaTokenInSospeso(): Promise<void> {
    const { value } = await Preferences.get({ key: CHIAVE_TOKEN_DA_ELIMINARE });
    if (value === null) {
      return;
    }
    try {
      await conAttesaMassima(this.messaggistica.eliminaToken());
      await Preferences.remove({ key: CHIAVE_TOKEN_DA_ELIMINARE });
    } catch {
      // Ancora offline: si riprova al prossimo avvio.
    }
  }

  private async tokenSalvato(): Promise<string | null> {
    return (await Preferences.get({ key: CHIAVE_TOKEN })).value;
  }

  private ascolta(): void {
    if (this.ascoltoAvviato) {
      return;
    }
    this.ascoltoAvviato = true;
    this.messaggistica.inPrimoPiano((messaggio) => void this.mostraInPrimoPiano(messaggio));
    this.browser.messaggiServiceWorker((dati) => {
      const messaggio = dati as { tipo?: string; url?: string } | null;
      if (messaggio?.tipo === 'casa-apri' && messaggio.url) {
        void this.router.navigateByUrl(messaggio.url);
      }
    });
  }

  /** Con l'app aperta: messaggio non bloccante con il pulsante "Apri". */
  private async mostraInPrimoPiano(messaggio: MessaggioPush): Promise<void> {
    const toast = await this.toast.create({
      header: messaggio.titolo,
      message: messaggio.testo,
      duration: 8000,
      position: 'top',
      buttons: messaggio.url
        ? [{ text: 'Apri', handler: () => void this.router.navigateByUrl(messaggio.url!) }]
        : [{ text: 'OK', role: 'cancel' }],
    });
    await toast.present();
  }
}

function conAttesaMassima<T>(promessa: Promise<T>): Promise<T> {
  return Promise.race([
    promessa,
    new Promise<T>((_, reject) => setTimeout(() => reject(new Error('Tempo scaduto')), ATTESA_MASSIMA_MS)),
  ]);
}
