import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { Router } from '@angular/router';
import type { ViewWillEnter } from '@ionic/angular';
import {
  AlertController,
  IonBadge,
  IonButton,
  IonButtons,
  IonContent,
  IonFab,
  IonFabButton,
  IonHeader,
  IonIcon,
  IonItem,
  IonItemDivider,
  IonItemGroup,
  IonItemOption,
  IonItemOptions,
  IonItemSliding,
  IonLabel,
  IonList,
  IonNote,
  IonSearchbar,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import {
  add,
  chevronBack,
  chevronForward,
  funnel,
  pricetag,
  repeatOutline,
  swapHorizontal,
  swapVertical,
  trash,
} from 'ionicons/icons';

import { CategorieService } from '../anagrafiche/categorie.service';
import { registraIconeAnagrafiche } from '../anagrafiche/icone';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { RicorrenzeService } from '../anagrafiche/ricorrenze.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type {
  Categoria,
  FiltriMovimenti,
  ImpostazioniRipartizione,
  ModalitaPagamento,
  MovimentiMese,
  Movimento,
} from '../core/modelli';
import { RipartizioneService } from '../ripartizione/ripartizione.service';
import { mostraAvvisiSoglia } from '../shared/avvisi-soglia';
import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';

import type { Autore } from './filtri-movimenti.component';
import { FiltriMovimentiComponent } from './filtri-movimenti.component';
import { MovimentiService } from './movimenti.service';
import { MovimentoModaleComponent } from './movimento-modale.component';

interface Mese {
  anno: number;
  /** 1-12 */
  mese: number;
}

interface Giorno {
  data: string;
  movimenti: Movimento[];
}

/** Distanza orizzontale minima (px) perché un trascinamento cambi mese. */
const SOGLIA_SWIPE = 60;

/** Scheda Movimenti: mese selezionabile, totali, elenco per giorno, filtri e inserimento rapido. */
@Component({
  selector: 'app-movimenti',
  templateUrl: 'movimenti.page.html',
  styleUrls: ['movimenti.page.scss'],
  imports: [
    CurrencyPipe,
    DatePipe,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonButton,
    IonBadge,
    IonContent,
    IonSearchbar,
    IonList,
    IonItemGroup,
    IonItemDivider,
    IonItemSliding,
    IonItem,
    IonItemOptions,
    IonItemOption,
    IonIcon,
    IonLabel,
    IonNote,
    IonText,
    IonSkeletonText,
    IonFab,
    IonFabButton,
    SelettoreAbitazioneComponent,
  ],
})
export class MovimentiPage implements ViewWillEnter {
  private readonly servizio = inject(MovimentiService);
  private readonly categorieService = inject(CategorieService);
  private readonly modalitaService = inject(ModalitaPagamentoService);
  private readonly ricorrenzeService = inject(RicorrenzeService);
  private readonly ripartizioneService = inject(RipartizioneService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);
  private readonly router = inject(Router);

  readonly mese = signal<Mese>(meseDi(new Date()));
  readonly filtri = signal<FiltriMovimenti>({});
  readonly testo = signal('');
  readonly dati = signal<MovimentiMese | null>(null);
  readonly categorie = signal<Categoria[]>([]);
  readonly modalita = signal<ModalitaPagamento[]>([]);
  /** Impostazioni della ripartizione: il modale mostra "Pagato da" e "Dividi" solo se attiva. */
  readonly ripartizione = signal<ImpostazioniRipartizione | null>(null);

  /** Autori visti nei movimenti caricati, per il filtro "Registrati da". */
  private readonly autoriVisti = signal(new Map<number, string>());
  private richiesta = 0;
  private primoIngresso = true;
  private inizioSwipe: number | null = null;

  readonly primoDelMese = computed(() => new Date(this.mese().anno, this.mese().mese - 1, 1));
  readonly filtriAttivi = computed(
    () => Object.values(this.filtri()).filter((v) => v !== null && v !== undefined).length,
  );

  readonly giorni = computed<Giorno[]>(() => {
    const gruppi: Giorno[] = [];
    for (const m of this.dati()?.movimenti ?? []) {
      const ultimo = gruppi.at(-1);
      if (ultimo?.data === m.data) {
        ultimo.movimenti.push(m);
      } else {
        gruppi.push({ data: m.data, movimenti: [m] });
      }
    }
    return gruppi;
  });

  readonly autori = computed<Autore[]>(() => {
    const mappa = new Map(this.autoriVisti());
    const me = this.abitazioneCorrente.me();
    if (me) {
      mappa.set(me.id, me.nomeVisualizzato ?? me.email);
    }
    return [...mappa].map(([id, nome]) => ({ id, nome })).sort((a, b) => a.nome.localeCompare(b.nome));
  });

  private readonly categoriePerId = computed(() => new Map(this.categorie().map((c) => [c.id, c])));

  constructor() {
    addIcons({
      add,
      chevronBack,
      chevronForward,
      funnel,
      pricetag,
      repeatOutline,
      swapHorizontal,
      swapVertical,
      trash,
    });
    registraIconeAnagrafiche();

    // Ricarica quando cambiano abitazione, mese, filtri o testo cercato.
    effect(() => {
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      const mese = this.mese();
      const filtri = { ...this.filtri(), testo: this.testo() || null };
      if (abitazioneId !== null) {
        untracked(() => void this.caricaMovimenti(mese, filtri));
      }
    });
    // Anagrafiche e, alla prima apertura dell'abitazione nella sessione, movimenti ricorrenti dovuti.
    effect(() => {
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      if (abitazioneId !== null) {
        untracked(() => {
          void this.caricaAnagrafiche();
          void this.generaRicorrenze(abitazioneId);
        });
      }
    });
  }

  /** Al ritorno sulla scheda: anagrafiche e movimenti possono essere cambiati altrove. */
  ionViewWillEnter(): void {
    if (this.primoIngresso) {
      this.primoIngresso = false;
      return;
    }
    if (this.abitazioneCorrente.abitazioneId() !== null) {
      void this.caricaAnagrafiche();
      void this.ricarica();
    }
  }

  spostaMese(delta: number): void {
    this.mese.update(({ anno, mese }) => meseDi(new Date(anno, mese - 1 + delta, 1)));
  }

  inizioTocco(evento: TouchEvent): void {
    this.inizioSwipe = evento.changedTouches[0]?.clientX ?? null;
  }

  fineTocco(evento: TouchEvent): void {
    const fine = evento.changedTouches[0]?.clientX;
    if (this.inizioSwipe !== null && fine !== undefined) {
      const delta = fine - this.inizioSwipe;
      if (Math.abs(delta) >= SOGLIA_SWIPE) {
        this.spostaMese(delta < 0 ? 1 : -1);
      }
    }
    this.inizioSwipe = null;
  }

  cerca(valore: string | null | undefined): void {
    this.testo.set((valore ?? '').trim());
  }

  icona(m: Movimento): string {
    if (m.tipo === 'Giroconto') {
      return 'swap-horizontal';
    }
    return this.categoriePerId().get(m.categoriaId ?? -1)?.icona ?? 'pricetag';
  }

  /** "Pagato da Mario · diviso in 2" per le uscite che entrano nei conti tra i membri. */
  ripartita(m: Movimento): string | null {
    if (!m.divisione || !m.pagatoDaNome) {
      return null;
    }
    const divisione = m.divisione === 'Personale' ? 'solo sua' : `diviso in ${m.quote?.length ?? 0}`;
    return `Pagato da ${m.pagatoDaNome} · ${divisione}`;
  }

  colore(m: Movimento): string {
    if (m.tipo === 'Giroconto') {
      return 'var(--ion-color-medium)';
    }
    return this.categoriePerId().get(m.categoriaId ?? -1)?.colore ?? 'var(--ion-color-medium)';
  }

  async apri(movimento?: Movimento): Promise<void> {
    if (movimento?.bollettaId) {
      // Il pagamento di una bolletta si modifica o annulla solo dalla bolletta.
      const toast = await this.toast.create({
        message: 'È il pagamento di una bolletta: modificalo dalla scheda Bollette.',
        duration: 4000,
        buttons: [{ text: 'Apri', handler: () => void this.router.navigateByUrl('/tabs/bollette') }],
      });
      await toast.present();
      return;
    }
    const modale = await this.modali.create({
      component: MovimentoModaleComponent,
      componentProps: {
        movimento: movimento ?? null,
        categorie: this.categorie(),
        modalita: this.modalita(),
        ripartizione: this.ripartizione(),
      },
    });
    await modale.present();
    const { data, role } = await modale.onWillDismiss<Movimento>();
    if (role === 'salvato') {
      await mostraAvvisiSoglia(this.toast, data?.avvisiSoglia);
      await this.ricarica();
    }
  }

  async apriFiltri(): Promise<void> {
    const modale = await this.modali.create({
      component: FiltriMovimentiComponent,
      componentProps: {
        filtri: this.filtri(),
        categorie: this.categorie(),
        modalita: this.modalita(),
        autori: this.autori(),
      },
      breakpoints: [0, 0.6, 1],
      initialBreakpoint: 0.6,
    });
    await modale.present();
    const { data, role } = await modale.onWillDismiss<FiltriMovimenti>();
    if (role === 'applica' && data) {
      this.filtri.set(data);
    }
  }

  async elimina(movimento: Movimento, sliding: IonItemSliding): Promise<void> {
    await sliding.close();
    const alert = await this.alert.create({
      header: 'Eliminare il movimento?',
      message: movimento.descrizione ?? movimento.categoriaNome ?? 'Giroconto',
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Elimina', role: 'destructive' },
      ],
    });
    await alert.present();
    const { role } = await alert.onDidDismiss();
    if (role !== 'destructive') {
      return;
    }
    try {
      await this.servizio.elimina(movimento.id);
      await this.ricarica();
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  private ricarica(): Promise<void> {
    return this.caricaMovimenti(this.mese(), { ...this.filtri(), testo: this.testo() || null });
  }

  private async caricaMovimenti(mese: Mese, filtri: FiltriMovimenti): Promise<void> {
    const numero = ++this.richiesta;
    try {
      const dati = await this.servizio.mese(mese.anno, mese.mese, filtri);
      if (numero !== this.richiesta) {
        return; // Risposta superata da una richiesta più recente.
      }
      this.dati.set(dati);
      this.autoriVisti.update((mappa) => {
        const nuova = new Map(mappa);
        dati.movimenti.forEach((m) => nuova.set(m.creatoDaUtenteId, m.creatoDaNome));
        return nuova;
      });
    } catch (errore) {
      if (numero === this.richiesta) {
        this.dati.set({ anno: mese.anno, mese: mese.mese, movimenti: [], totaleEntrate: 0, totaleUscite: 0, saldo: 0 });
        await this.mostraErrore(errore);
      }
    }
  }

  private async caricaAnagrafiche(): Promise<void> {
    try {
      const [categorie, modalita] = await Promise.all([
        this.categorieService.elenco({ includiInattive: true }),
        this.modalitaService.elenco({ includiInattive: true }),
      ]);
      this.categorie.set(categorie);
      this.modalita.set(modalita);
    } catch (errore) {
      await this.mostraErrore(errore);
    }
    try {
      this.ripartizione.set(await this.ripartizioneService.impostazioni());
    } catch {
      // Senza impostazioni il modale funziona come con la ripartizione disattivata.
      this.ripartizione.set(null);
    }
  }

  /**
   * Registra i movimenti ricorrenti dovuti (una volta per abitazione nella sessione): se ne ha
   * registrati ricarica il mese e lo segnala; gli avvisi (anagrafiche disattivate) in un toast warning.
   */
  private async generaRicorrenze(abitazioneId: number): Promise<void> {
    try {
      const esito = await this.ricorrenzeService.eseguiUnaVolta(abitazioneId);
      if (!esito || esito.movimentiCreati === 0 || this.abitazioneCorrente.abitazioneId() !== abitazioneId) {
        return;
      }
      await this.ricarica();
      const n = esito.movimentiCreati;
      const conferma = await this.toast.create({
        message: n === 1 ? 'Registrato 1 movimento ricorrente' : `Registrati ${n} movimenti ricorrenti`,
        duration: 3000,
        color: 'success',
      });
      await conferma.present();

      const avvisi = esito.ricorrenze.flatMap((r) => r.avvisi);
      if (avvisi.length > 0) {
        const avviso = await this.toast.create({
          message: avvisi.join('\n'),
          duration: 6000,
          color: 'warning',
          buttons: [
            { text: 'Ricorrenze', handler: () => void this.router.navigateByUrl('/tabs/impostazioni/ricorrenze') },
          ],
        });
        await avviso.present();
      }
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    const toast = await this.toast.create({ message: messaggioErrore(errore), duration: 3000, color: 'danger' });
    await toast.present();
  }
}

function meseDi(data: Date): Mese {
  return { anno: data.getFullYear(), mese: data.getMonth() + 1 };
}
