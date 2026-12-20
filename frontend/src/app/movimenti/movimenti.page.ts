import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { Router } from '@angular/router';
import type { ModalOptions, RefresherCustomEvent, ViewWillEnter, ViewWillLeave } from '@ionic/angular';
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
  IonListHeader,
  IonNote,
  IonRefresher,
  IonRefresherContent,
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
  cloudOfflineOutline,
  cloudUploadOutline,
  documentAttachOutline,
  eyeOffOutline,
  eyeOutline,
  funnel,
  pricetag,
  repeatOutline,
  swapHorizontal,
  swapVertical,
  trash,
} from 'ionicons/icons';

import { CategorieService } from '../anagrafiche/categorie.service';
import { FornitoriService } from '../anagrafiche/fornitori.service';
import { GenerazioneRicorrenzeService } from '../anagrafiche/generazione-ricorrenze.service';
import { registraIconeAnagrafiche } from '../anagrafiche/icone';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { ServeConnessione, messaggioErrore } from '../core/errori';
import type {
  Categoria,
  FiltriMovimenti,
  Fornitore,
  ImpostazioniRipartizione,
  ModalitaPagamento,
  MovimentiMese,
  Movimento,
} from '../core/modelli';
import { DatiNonDisponibiliOffline } from '../core/offline/cache-dati.service';
import { CodaMovimentiService, type OperazioneInCoda } from '../core/offline/coda-movimenti.service';
import { ConnettivitaService } from '../core/offline/connettivita.service';
import { SincronizzazioneService } from '../core/offline/sincronizzazione.service';
import { StatoSincronizzazioneService } from '../core/offline/stato-sincronizzazione.service';
import { RipartizioneService } from '../ripartizione/ripartizione.service';
import { mostraAvvisiSoglia } from '../shared/avvisi-soglia';
import { PrimaLettura } from '../shared/prima-lettura';
import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';
import { StatoOfflineComponent } from '../shared/stato-offline/stato-offline.component';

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
    IonRefresher,
    IonRefresherContent,
    IonSearchbar,
    IonList,
    IonListHeader,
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
    StatoOfflineComponent,
  ],
})
export class MovimentiPage implements ViewWillEnter, ViewWillLeave {
  private readonly servizio = inject(MovimentiService);
  private readonly categorieService = inject(CategorieService);
  private readonly modalitaService = inject(ModalitaPagamentoService);
  private readonly fornitoriService = inject(FornitoriService);
  private readonly generazione = inject(GenerazioneRicorrenzeService);
  private readonly ripartizioneService = inject(RipartizioneService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);
  private readonly router = inject(Router);
  private readonly coda = inject(CodaMovimentiService);
  private readonly connettivita = inject(ConnettivitaService);
  private readonly statoSincronizzazione = inject(StatoSincronizzazioneService);
  private readonly sincronizzazione = inject(SincronizzazioneService);

  readonly mese = signal<Mese>(meseDi(new Date()));
  /** Data dei dati mostrati se arrivano dalla cache del dispositivo (offline); null se dal server. */
  readonly salvatoIl = signal<string | null>(null);
  /** Offline, mese mai consultato su questo dispositivo. */
  readonly nonDisponibile = signal(false);

  /** Movimenti del mese ancora sul dispositivo: in cima all'elenco, esclusi dai totali. */
  readonly inCoda = computed<OperazioneInCoda[]>(() => {
    const abitazioneId = this.abitazioneCorrente.abitazioneId();
    const { anno, mese } = this.mese();
    return abitazioneId === null ? [] : this.coda.delMese(abitazioneId, anno, mese);
  });
  readonly notaTotali = computed(() => {
    const n = this.inCoda().length;
    if (n === 0) {
      return null;
    }
    return n === 1 ? 'esclusi 1 movimento non sincronizzato' : `esclusi ${n} movimenti non sincronizzati`;
  });
  readonly filtri = signal<FiltriMovimenti>({});
  readonly testo = signal('');
  readonly dati = signal<MovimentiMese | null>(null);
  readonly categorie = signal<Categoria[]>([]);
  readonly modalita = signal<ModalitaPagamento[]>([]);
  /** Anche i disattivati: il modale mostra quello già indicato nel movimento. */
  readonly fornitori = signal<Fornitore[]>([]);
  /** Il modale si apre con le anagrafiche già lette (server o dispositivo). */
  private readonly letturaAnagrafiche = new PrimaLettura();
  /** Un modale richiesto e non ancora presentato: le richieste successive si ignorano. */
  private aperturaInCorso = false;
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

  /**
   * Righe con importo nascosto che l'utente ha scelto di mostrare: `m:<id>` per i movimenti del
   * server, `c:<chiaveClient>` per quelli in coda. Si svuota lasciando la scheda o cambiando mese o abitazione.
   */
  readonly mostrati = signal<ReadonlySet<string>>(new Set());

  constructor() {
    addIcons({
      add,
      chevronBack,
      chevronForward,
      cloudOfflineOutline,
      cloudUploadOutline,
      documentAttachOutline,
      eyeOffOutline,
      eyeOutline,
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
    // Cambiando mese o abitazione gli importi mostrati tornano nascosti.
    effect(() => {
      this.abitazioneCorrente.abitazioneId();
      this.mese();
      untracked(() => this.mostrati.set(new Set()));
    });
    // Anagrafiche e, alla prima apertura dell'abitazione nella sessione, movimenti ricorrenti dovuti.
    effect(() => {
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      if (abitazioneId !== null) {
        untracked(() => {
          // Quelle dell'abitazione precedente non vanno proposte, nemmeno se la lettura fallisce.
          this.categorie.set([]);
          this.modalita.set([]);
          this.fornitori.set([]);
          this.ripartizione.set(null);
          this.letturaAnagrafiche.avvia(this.caricaAnagrafiche());
          void this.generaRicorrenze(abitazioneId);
        });
      }
    });
    // Movimenti in coda registrati dal server, o connessione tornata: dati di nuovo dal server.
    let primo = true;
    effect(() => {
      const sincronizzati = this.statoSincronizzazione.sincronizzati();
      const online = this.connettivita.online();
      if (primo) {
        primo = false;
        return;
      }
      if ((sincronizzati > 0 || online) && this.abitazioneCorrente.abitazioneId() !== null) {
        untracked(() => {
          void this.ricarica();
          if (online) {
            void this.caricaAnagrafiche();
          }
        });
      }
    });
  }

  /** Voce "Importa da Excel": pagina dell'importazione guidata. */
  apriImportazione(): void {
    void this.router.navigateByUrl('/tabs/movimenti/importazione');
  }

  /** Dopo un'importazione la pagina si apre sul mese indicato nell'indirizzo (?anno=&mese=). */
  private meseDaIndirizzo(): boolean {
    const { anno, mese } = this.router.parseUrl(this.router.url).queryParams as Record<string, string | undefined>;
    const a = Number(anno);
    const m = Number(mese);
    if (!Number.isInteger(a) || !Number.isInteger(m) || m < 1 || m > 12 || a < 1900 || a > 9999) {
      return false;
    }
    this.mese.set({ anno: a, mese: m });
    return true;
  }

  /** Al ritorno sulla scheda: anagrafiche e movimenti possono essere cambiati altrove. */
  ionViewWillEnter(): void {
    if (this.meseDaIndirizzo()) {
      this.primoIngresso = false;
      void this.ricarica();
      return;
    }
    if (this.primoIngresso) {
      this.primoIngresso = false;
      return;
    }
    if (this.abitazioneCorrente.abitazioneId() !== null) {
      void this.caricaAnagrafiche();
      void this.ricarica();
    }
  }

  /** Lasciando la scheda gli importi mostrati tornano nascosti. */
  ionViewWillLeave(): void {
    this.mostrati.set(new Set());
  }

  /** Movimento del server con importo da nascondere: lo dice il server, secondo la categoria. */
  nascosto(m: Movimento): boolean {
    return m.importoNascosto === true;
  }

  /** Movimento in coda con importo da nascondere: il server non c'è ancora, decide la categoria salvata. */
  nascostoInCoda(op: OperazioneInCoda): boolean {
    const categoriaId = op.richiesta.categoriaId;
    return categoriaId != null && this.categoriePerId().get(categoriaId)?.importoNascosto === true;
  }

  /** Mostra o rinasconde l'importo di una riga, senza aprirne il dettaglio. */
  mostraOnasconde(chiave: string, evento: Event): void {
    evento.stopPropagation();
    this.mostrati.update((mostrati) => {
      const nuovi = new Set(mostrati);
      if (!nuovi.delete(chiave)) {
        nuovi.add(chiave);
      }
      return nuovi;
    });
  }

  /** Trascinamento verso il basso: dati riletti e coda inviata, senza ricaricare l'app. */
  async aggiorna(evento: RefresherCustomEvent): Promise<void> {
    // Non si attende: a invio riuscito l'elenco si ricarica da sé.
    void this.sincronizzazione.sincronizza();
    try {
      await Promise.all([this.ricarica(), this.caricaAnagrafiche()]);
    } finally {
      await evento.target.complete();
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

  /** "Spesa alimentare · Esselunga": categoria e, se indicato, fornitore. Vuoto per un giroconto. */
  categoriaEFornitore(categoria: string | null, fornitore: string | null | undefined): string {
    return [categoria, fornitore].filter((v) => !!v).join(' · ');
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
    if (movimento && !movimento.daDareAvere && !navigator.onLine) {
      // Offline si inseriscono nuovi movimenti, non si modificano quelli già sul server
      // (il saldo di una voce dare/avere si apre in sola lettura).
      await this.mostraErrore(new ServeConnessione());
      return;
    }
    const modale = await this.presentaModulo(() => ({
      component: MovimentoModaleComponent,
      componentProps: {
        movimento: movimento ?? null,
        categorie: this.categorie(),
        modalita: this.modalita(),
        fornitori: this.fornitori(),
        ripartizione: this.ripartizione(),
      },
    }));
    if (!modale) {
      return;
    }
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
        fornitori: this.fornitori(),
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

  /** Movimento in coda: si corregge sul dispositivo (anche offline) e torna in attesa di invio. */
  async apriInCoda(operazione: OperazioneInCoda): Promise<void> {
    if (!this.correggibile(operazione)) {
      return;
    }
    const modale = await this.presentaModulo(() => ({
      component: MovimentoModaleComponent,
      componentProps: {
        inCoda: operazione,
        categorie: this.categorie(),
        modalita: this.modalita(),
        fornitori: this.fornitori(),
        ripartizione: this.ripartizione(),
      },
    }));
    await modale?.onWillDismiss();
  }

  /**
   * Attende le anagrafiche e presenta il modulo; `opzioni` si legge dopo l'attesa.
   * Null se un altro modulo è già in apertura.
   */
  private async presentaModulo(opzioni: () => ModalOptions): Promise<HTMLIonModalElement | null> {
    if (this.aperturaInCorso) {
      return null;
    }
    this.aperturaInCorso = true;
    try {
      await this.letturaAnagrafiche.pronta();
      const modale = await this.modali.create(opzioni());
      await modale.present();
      return modale;
    } finally {
      this.aperturaInCorso = false;
    }
  }

  /** Da correggere per "non più membro": l'abitazione non accetta più movimenti, si può solo scartare. */
  correggibile(operazione: OperazioneInCoda): boolean {
    return operazione.stato !== 'InInvio' && operazione.errore?.status !== 404;
  }

  /** Il movimento in coda non verrà mai inviato. */
  async scarta(operazione: OperazioneInCoda, sliding?: IonItemSliding): Promise<void> {
    await sliding?.close();
    const alert = await this.alert.create({
      header: 'Scartare il movimento?',
      message: 'Non è ancora stato registrato: scartandolo non verrà mai inviato.',
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Scarta', role: 'destructive' },
      ],
    });
    await alert.present();
    const { role } = await alert.onDidDismiss();
    if (role !== 'destructive') {
      return;
    }
    try {
      await this.coda.elimina(operazione.chiaveClient);
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  async elimina(movimento: Movimento, sliding: IonItemSliding): Promise<void> {
    await sliding.close();
    if (!navigator.onLine) {
      await this.mostraErrore(new ServeConnessione());
      return;
    }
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
      const { dati, origine, salvatoIl } = await this.servizio.meseConOrigine(mese.anno, mese.mese, filtri);
      if (numero !== this.richiesta) {
        return; // Risposta superata da una richiesta più recente.
      }
      this.salvatoIl.set(origine === 'cache' ? salvatoIl : null);
      this.nonDisponibile.set(false);
      this.dati.set(dati);
      this.autoriVisti.update((mappa) => {
        const nuova = new Map(mappa);
        dati.movimenti.forEach((m) => nuova.set(m.creatoDaUtenteId, m.creatoDaNome));
        return nuova;
      });
    } catch (errore) {
      if (numero === this.richiesta) {
        this.dati.set({ anno: mese.anno, mese: mese.mese, movimenti: [], totaleEntrate: 0, totaleUscite: 0, saldo: 0 });
        this.salvatoIl.set(null);
        // Mese mai consultato offline: lo dice la pagina al posto di un elenco vuoto.
        this.nonDisponibile.set(errore instanceof DatiNonDisponibiliOffline);
        if (!this.nonDisponibile()) {
          await this.mostraErrore(errore);
        }
      }
    }
  }

  private async caricaAnagrafiche(): Promise<void> {
    const abitazioneId = this.abitazioneCorrente.abitazioneId();
    // Una risposta che arriva dopo il cambio di abitazione si scarta.
    const superata = () => abitazioneId !== this.abitazioneCorrente.abitazioneId();
    try {
      const [categorie, modalita] = await Promise.all([
        this.categorieService.elenco({ includiInattive: true }),
        this.modalitaService.elenco({ includiInattive: true }),
      ]);
      if (superata()) {
        return;
      }
      this.categorie.set(categorie);
      this.modalita.set(modalita);
    } catch (errore) {
      await this.mostraErrore(errore);
    }
    try {
      const fornitori = await this.fornitoriService.elenco({ includiInattive: true });
      if (superata()) {
        return;
      }
      this.fornitori.set(fornitori);
    } catch {
      // Senza fornitori (es. offline mai scaricati) il campo propone solo "Nessuno".
    }
    try {
      const ripartizione = await this.ripartizioneService.impostazioni();
      if (!superata()) {
        this.ripartizione.set(ripartizione);
      }
    } catch {
      // Senza impostazioni il modale funziona come con la ripartizione disattivata.
      if (!superata()) {
        this.ripartizione.set(null);
      }
    }
  }

  /** Movimenti e bollette ricorrenti dovuti, una volta per abitazione nella sessione. */
  private generaRicorrenze(abitazioneId: number): Promise<void> {
    return this.generazione.generaSeNecessario(abitazioneId, () => this.ricarica());
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    const toast = await this.toast.create({ message: messaggioErrore(errore), duration: 3000, color: 'danger' });
    await toast.present();
  }
}

function meseDi(data: Date): Mese {
  return { anno: data.getFullYear(), mese: data.getMonth() + 1 };
}
