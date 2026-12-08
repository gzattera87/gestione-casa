import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, effect, inject, untracked } from '@angular/core';
import { ToastController } from '@ionic/angular';
import { firstValueFrom, timeout } from 'rxjs';

import { environment } from '../../../environments/environment';
import { mostraAvvisiSoglia } from '../../shared/avvisi-soglia';
import { AuthService } from '../auth.service';
import { messaggioErrore } from '../errori';
import type { AvvisoSoglia, MovimentiMese, Movimento } from '../modelli';
import { SbloccoBiometricoService } from '../sblocco-biometrico.service';

import { CacheDatiService, chiaveCache } from './cache-dati.service';
import { CodaMovimentiService, type ErroreOperazione, type OperazioneInCoda } from './coda-movimenti.service';
import { ConnettivitaService, erroreDiRete } from './connettivita.service';
import { StatoSincronizzazioneService } from './stato-sincronizzazione.service';

/** Attese prima dei nuovi tentativi dopo errori di rete o del server: 5 s, 30 s, 2 min, poi ogni 10 min. */
export const ATTESE_MS = [5_000, 30_000, 120_000, 600_000];

/** Oltre questo tempo l'invio si considera fallito per la rete (con la chiave, ripeterlo non duplica). */
export const TIMEOUT_INVIO_MS = 15_000;

type Esito =
  | { tipo: 'inviato'; movimento: Movimento | null }
  | { tipo: 'riprova' }
  | { tipo: 'sessione' }
  | { tipo: 'daCorreggere'; errore: ErroreOperazione };

/**
 * Invia i movimenti in coda (design D5): all'avvio, al ritorno della rete, quando l'app torna
 * visibile, con "Sincronizza ora" e al timer del prossimo tentativo. Un ciclo per volta (anche tra
 * più schede), in ordine di inserimento, ciascuno all'abitazione in cui è stato inserito.
 */
@Injectable({ providedIn: 'root' })
export class SincronizzazioneService {
  private readonly http = inject(HttpClient);
  private readonly coda = inject(CodaMovimentiService);
  private readonly cache = inject(CacheDatiService);
  private readonly auth = inject(AuthService);
  private readonly sblocco = inject(SbloccoBiometricoService);
  private readonly connettivita = inject(ConnettivitaService);
  private readonly toast = inject(ToastController);

  private readonly stato = inject(StatoSincronizzazioneService);
  readonly inCorso = this.stato.inCorso.asReadonly();
  readonly sincronizzati = this.stato.sincronizzati.asReadonly();

  private uidAvviato: string | null = null;
  private ascoltatoriRegistrati = false;
  private ciclo: Promise<void> | null = null;
  private timer: { id: ReturnType<typeof setTimeout>; il: number } | null = null;

  constructor() {
    // Un movimento appena messo in coda con il browser "online" (rete caduta durante il salvataggio):
    // primo nuovo tentativo dopo la prima attesa. Offline ci pensa l'evento "online".
    let precedenti = 0;
    effect(() => {
      const numero = this.coda.numero();
      if (numero > precedenti && this.uidAvviato && !this.stato.inCorso()) {
        untracked(() => this.pianifica(ATTESE_MS[0]));
      }
      precedenti = numero;
    });
  }

  /** Dopo l'autenticazione (e lo sblocco): carica la coda dell'utente e la invia. */
  async avvia(): Promise<void> {
    await this.auth.pronto;
    const uid = this.auth.utente()?.uid ?? null;
    if (!uid || uid === this.uidAvviato) {
      return;
    }
    this.uidAvviato = uid;
    this.registraAscoltatori();
    await this.coda.carica();
    // App chiusa durante un invio: torna in attesa; grazie alla chiave il nuovo invio non duplica.
    for (const op of this.coda.operazioni().filter((o) => o.stato === 'InInvio')) {
      await this.coda.salva({ ...op, stato: 'InAttesa' });
    }
    await this.sincronizza();
  }

  /** Al logout: niente più invii finché non si riavvia con un utente. */
  ferma(): void {
    this.uidAvviato = null;
    this.annullaTimer();
  }

  /** Invia ora (anche prima del prossimo tentativo programmato). Se un ciclo è in corso, attende quello. */
  sincronizza(): Promise<void> {
    this.ciclo ??= this.conLock().finally(() => (this.ciclo = null));
    return this.ciclo;
  }

  /** Programma un ciclo tra `ms` (se non ce n'è già uno prima). */
  pianifica(ms: number): void {
    const il = Date.now() + ms;
    if (this.timer && this.timer.il <= il) {
      return;
    }
    this.annullaTimer();
    const id = setTimeout(() => {
      this.timer = null;
      void this.sincronizza();
    }, ms);
    this.timer = { il, id };
  }

  private registraAscoltatori(): void {
    if (this.ascoltatoriRegistrati) {
      return;
    }
    this.ascoltatoriRegistrati = true;
    this.connettivita.quandoTornaOnline(() => void this.sincronizza());
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible') {
        void this.sincronizza();
      }
    });
  }

  /** Con più schede aperte un solo ciclo alla volta (Web Locks, dove disponibile). */
  private async conLock(): Promise<void> {
    const locks = typeof navigator !== 'undefined' ? navigator.locks : undefined;
    if (!locks?.request) {
      return this.esegui();
    }
    await locks.request('casa-sincronizzazione', { ifAvailable: true }, async (lock) => {
      if (lock) {
        await this.esegui();
      }
    });
  }

  private async esegui(): Promise<void> {
    if (!this.uidAvviato || !navigator.onLine || this.coda.numero() === 0) {
      return;
    }
    // L'app bloccata (sblocco biometrico) non chiama le API.
    if (!(await this.sblocco.attendiSblocco()) || !this.uidAvviato) {
      return;
    }
    this.annullaTimer();
    this.stato.inCorso.set(true);
    const avvisi: AvvisoSoglia[] = [];
    let inviati = 0;
    try {
      for (const { chiaveClient } of this.coda.operazioni()) {
        // Rilettura: nel frattempo può essere stata eliminata o corretta.
        const op = this.coda.operazioni().find((o) => o.chiaveClient === chiaveClient);
        if (op?.stato !== 'InAttesa') {
          continue;
        }
        await this.coda.salva({ ...op, stato: 'InInvio' });
        const esito = await this.invia(op);

        if (esito.tipo === 'inviato') {
          await this.coda.rimuovi(chiaveClient);
          await this.aggiornaCache(op, esito.movimento);
          avvisi.push(...(esito.movimento?.avvisiSoglia ?? []));
          inviati++;
        } else if (esito.tipo === 'daCorreggere') {
          // Le altre proseguono: questa aspetta l'utente.
          await this.coda.salva({ ...op, stato: 'DaCorreggere', errore: esito.errore });
        } else if (esito.tipo === 'riprova') {
          const previsto = op.prossimoTentativoIl ? Date.parse(op.prossimoTentativoIl) : 0;
          if (previsto > Date.now()) {
            // Tentativo anticipato (rete tornata, app di nuovo visibile...) prima di quello programmato:
            // fallito, non allunga l'attesa e resta valido il tentativo già previsto.
            await this.coda.salva({ ...op, stato: 'InAttesa' });
            this.pianifica(previsto - Date.now());
            break;
          }
          const tentativi = op.tentativi + 1;
          const attesa = ATTESE_MS[Math.min(tentativi, ATTESE_MS.length) - 1];
          await this.coda.salva({
            ...op,
            stato: 'InAttesa',
            tentativi,
            prossimoTentativoIl: new Date(Date.now() + attesa).toISOString(),
          });
          this.pianifica(attesa);
          break; // Inutile insistere con le successive.
        } else {
          // Sessione non più valida: la coda resta e verrà inviata dopo il nuovo login dello stesso utente.
          await this.coda.salva({ ...op, stato: 'InAttesa' });
          break;
        }
      }
    } finally {
      this.stato.inCorso.set(false);
      if (inviati > 0) {
        this.stato.sincronizzati.update((n) => n + 1);
      }
      if (avvisi.length > 0) {
        await mostraAvvisiSoglia(this.toast, avvisi);
      }
    }
  }

  private async invia(op: OperazioneInCoda): Promise<Esito> {
    const url = `${environment.apiUrl}/api/v1/abitazioni/${op.abitazioneId}/movimenti`;
    for (let rinnovato = false; ; rinnovato = true) {
      try {
        const movimento = await firstValueFrom(
          this.http.post<Movimento | null>(url, op.richiesta).pipe(timeout(TIMEOUT_INVIO_MS)),
        );
        // 201 (registrato ora) o 200 (già registrato con questa chiave: risposta persa).
        return { tipo: 'inviato', movimento };
      } catch (errore) {
        if (erroreDiRete(errore)) {
          this.connettivita.segnalaErroreRete();
          return { tipo: 'riprova' };
        }
        if (!(errore instanceof HttpErrorResponse)) {
          return { tipo: 'sessione' }; // Token non ottenibile per motivi diversi dalla rete.
        }
        if (errore.status >= 500 || errore.status === 429 || errore.status === 408) {
          return { tipo: 'riprova' };
        }
        if (errore.status === 401) {
          if (rinnovato) {
            return { tipo: 'sessione' };
          }
          const rinnovo = await this.auth.rinnovaToken();
          if (rinnovo === 'ok') {
            continue;
          }
          return rinnovo === 'rete' ? { tipo: 'riprova' } : { tipo: 'sessione' };
        }
        return { tipo: 'daCorreggere', errore: erroreOperazione(errore, op) };
      }
    }
  }

  /** Il movimento registrato entra nel mese salvato sul dispositivo (se quel mese è in cache). */
  private async aggiornaCache(op: OperazioneInCoda, movimento: Movimento | null): Promise<void> {
    if (!movimento) {
      return;
    }
    const chiave = chiaveCache(op.abitazioneId, `movimenti:${movimento.data.slice(0, 7)}`);
    await this.cache.aggiorna<MovimentiMese>(chiave, (mese) => {
      const movimenti = [...mese.movimenti.filter((m) => m.id !== movimento.id), { ...movimento, avvisiSoglia: [] }];
      movimenti.sort((a, b) => b.data.localeCompare(a.data) || b.id - a.id);
      const somma = (tipo: Movimento['tipo']) =>
        Math.round(movimenti.filter((m) => m.tipo === tipo).reduce((s, m) => s + m.importo * 100, 0)) / 100;
      const totaleEntrate = somma('Entrata');
      const totaleUscite = somma('Uscita');
      return {
        ...mese,
        movimenti,
        totaleEntrate,
        totaleUscite,
        saldo: Math.round((totaleEntrate - totaleUscite) * 100) / 100,
      };
    });
  }

  private annullaTimer(): void {
    if (this.timer) {
      clearTimeout(this.timer.id);
      this.timer = null;
    }
  }
}

interface ProblemDetails {
  errors?: Record<string, string[]>;
}

/**
 * Motivo leggibile del rifiuto, da mostrare dopo "Da correggere:". Un 404 sulla rotta
 * dell'abitazione significa che l'utente non ne è più membro.
 */
export function erroreOperazione(errore: HttpErrorResponse, op: OperazioneInCoda): ErroreOperazione {
  const campi = Object.fromEntries(
    Object.entries((errore.error as ProblemDetails | null)?.errors ?? {}).map(([campo, msg]) => [campo, msg[0] ?? '']),
  );
  let messaggio: string;
  if (errore.status === 404) {
    messaggio = `non sei più membro di ${op.anteprima.abitazioneNome}`;
  } else if (campi['categoriaId']?.includes('disattivata')) {
    messaggio = 'la categoria non è più attiva';
  } else if (
    campi['modalitaPagamentoId']?.includes('disattivata') ||
    campi['modalitaDestinazioneId']?.includes('disattivata')
  ) {
    messaggio = 'la modalità di pagamento non è più attiva';
  } else {
    const testo = messaggioErrore(errore);
    messaggio = testo.charAt(0).toLowerCase() + testo.slice(1);
  }
  return { status: errore.status, messaggio, ...(Object.keys(campi).length > 0 ? { campi } : {}) };
}
