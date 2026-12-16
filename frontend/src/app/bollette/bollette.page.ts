import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import type { ViewWillEnter } from '@ionic/angular';
import {
  AlertController,
  IonButtons,
  IonChip,
  IonContent,
  IonFab,
  IonFabButton,
  IonHeader,
  IonIcon,
  IonItem,
  IonItemOption,
  IonItemOptions,
  IonItemSliding,
  IonLabel,
  IonList,
  IonNote,
  IonSelect,
  IonSelectOption,
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
  type ModalOptions,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, arrowUndo, card, receipt, repeatOutline, trash } from 'ionicons/icons';

import { CategorieService } from '../anagrafiche/categorie.service';
import { GenerazioneRicorrenzeService } from '../anagrafiche/generazione-ricorrenze.service';
import { ModalitaPagamentoService } from '../anagrafiche/modalita-pagamento.service';
import { COLORE_TIPO_UTENZA, ICONA_TIPO_UTENZA, registraIconeUtenze, SIMBOLO_UNITA } from '../anagrafiche/utenze';
import { UtenzeService } from '../anagrafiche/utenze.service';
import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type { Bolletta, Categoria, FiltriBollette, ModalitaPagamento, Utenza } from '../core/modelli';
import { mostraAvvisiSoglia } from '../shared/avvisi-soglia';
import { LookupRicercaDirective } from '../shared/lookup-ricerca/lookup-ricerca.directive';
import { PrimaLettura } from '../shared/prima-lettura';
import { SelettoreAbitazioneComponent } from '../shared/selettore-abitazione/selettore-abitazione.component';
import { serveConnessione } from '../shared/serve-connessione';
import { StatoOfflineComponent } from '../shared/stato-offline/stato-offline.component';

import { BollettaModaleComponent } from './bolletta-modale.component';
import { BolletteService } from './bollette.service';
import { PagamentoModaleComponent } from './pagamento-modale.component';
import { COLORE_STATO, ETICHETTE_STATO } from './stato';

/**
 * Scheda Bollette: scadute e in scadenza in cima, poi le altre per scadenza decrescente
 * (ordinamento del server). Filtri per utenza e anno; paga, annulla pagamento, modifica, elimina.
 */
@Component({
  selector: 'app-bollette',
  templateUrl: 'bollette.page.html',
  styleUrls: ['bollette.page.scss'],
  imports: [
    CurrencyPipe,
    DatePipe,
    DecimalPipe,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonContent,
    LookupRicercaDirective,
    IonSelect,
    IonSelectOption,
    IonList,
    IonItemSliding,
    IonItem,
    IonItemOptions,
    IonItemOption,
    IonChip,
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
export class BollettePage implements ViewWillEnter {
  private readonly servizio = inject(BolletteService);
  private readonly utenzeService = inject(UtenzeService);
  private readonly modalitaService = inject(ModalitaPagamentoService);
  private readonly categorieService = inject(CategorieService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);
  private readonly generazione = inject(GenerazioneRicorrenzeService);

  readonly etichetteStato = ETICHETTE_STATO;
  readonly coloriStato = COLORE_STATO;
  readonly icone = ICONA_TIPO_UTENZA;
  readonly colori = COLORE_TIPO_UTENZA;
  readonly unita = SIMBOLO_UNITA;

  readonly bollette = signal<Bolletta[] | null>(null);
  readonly utenze = signal<Utenza[]>([]);
  readonly modalita = signal<ModalitaPagamento[]>([]);
  /** Per la modalità abituale delle categorie di sistema "Utenze" e "Rimborsi utenze". */
  private readonly categorie = signal<Categoria[]>([]);
  /** Si apre sull'anno corrente; la scelta resta finché la pagina vive (cioè per la sessione). */
  readonly filtri = signal<FiltriBollette>({ anno: new Date().getFullYear() });

  /** Anno corrente e i cinque precedenti, più l'anno prossimo per le bollette a cavallo. */
  readonly anni = computed(() => {
    const corrente = new Date().getFullYear();
    return Array.from({ length: 7 }, (_, i) => corrente + 1 - i);
  });

  private richiesta = 0;
  private primoIngresso = true;
  /** I moduli si aprono con le anagrafiche già lette (server o dispositivo). */
  private readonly letturaAnagrafiche = new PrimaLettura();
  /** Un modale richiesto e non ancora presentato: le richieste successive si ignorano. */
  private aperturaInCorso = false;

  constructor() {
    addIcons({ add, arrowUndo, card, receipt, repeatOutline, trash });
    registraIconeUtenze();

    effect(() => {
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      const filtri = this.filtri();
      if (abitazioneId !== null) {
        untracked(() => void this.caricaBollette(filtri));
      }
    });
    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        untracked(() => {
          // Quelle dell'abitazione precedente non vanno proposte, nemmeno se la lettura fallisce.
          this.utenze.set([]);
          this.modalita.set([]);
          this.categorie.set([]);
          this.letturaAnagrafiche.avvia(this.caricaAnagrafiche());
        });
      }
    });
    // Alla prima apertura dell'abitazione nella sessione (qui o in Movimenti): bollette e movimenti ricorrenti dovuti.
    effect(() => {
      const abitazioneId = this.abitazioneCorrente.abitazioneId();
      if (abitazioneId !== null) {
        untracked(() => void this.generazione.generaSeNecessario(abitazioneId, () => this.ricarica()));
      }
    });
  }

  /** Al ritorno sulla scheda: gli stati dipendono dalla data, utenze e modalità possono essere cambiate. */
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

  filtra(modifica: FiltriBollette): void {
    this.filtri.update((f) => ({ ...f, ...modifica }));
  }

  async apri(bolletta?: Bolletta): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    const modale = await this.presentaModulo(() => ({
      component: BollettaModaleComponent,
      componentProps: { bolletta: bolletta ?? null, utenze: this.utenze() },
    }));
    if (!modale) {
      return;
    }
    const { data, role } = await modale.onWillDismiss<Bolletta>();
    if (role === 'salvata') {
      if (data?.avvisi.length) {
        await this.mostraMessaggio(data.avvisi.join(' '), 'warning');
      }
      await this.ricarica();
    }
  }

  async paga(bolletta: Bolletta, sliding?: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding?.close();
    const modale = await this.presentaModulo(() => ({
      component: PagamentoModaleComponent,
      componentProps: {
        bolletta,
        modalita: this.modalita(),
        modalitaAbitualeId: this.utenze().find((u) => u.id === bolletta.utenzaId)?.modalitaPagamentoId ?? null,
        modalitaCategoriaId: this.categoriaDiSistema(bolletta)?.modalitaPagamentoId ?? null,
      },
      breakpoints: [0, 0.7, 1],
      initialBreakpoint: 0.7,
    }));
    if (!modale) {
      return;
    }
    const { data, role } = await modale.onWillDismiss<Bolletta>();
    if (role === 'pagata') {
      await mostraAvvisiSoglia(this.toast, data?.avvisiSoglia);
      await this.ricarica();
    }
  }

  async annullaPagamento(bolletta: Bolletta, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    if (
      !(await this.conferma('Annullare il pagamento?', 'Il movimento collegato verrà eliminato.', 'Annulla pagamento'))
    ) {
      return;
    }
    try {
      await this.servizio.annullaPagamento(bolletta.id);
      await this.ricarica();
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  async elimina(bolletta: Bolletta, sliding: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding.close();
    const messaggio = bolletta.dataPagamento
      ? 'La bolletta è pagata: verrà eliminato anche il movimento collegato.'
      : bolletta.utenzaNome;
    if (!(await this.conferma('Eliminare la bolletta?', messaggio, 'Elimina'))) {
      return;
    }
    try {
      await this.servizio.elimina(bolletta.id);
      await this.ricarica();
    } catch (errore) {
      await this.mostraErrore(errore);
    }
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

  private async conferma(titolo: string, messaggio: string, azione: string): Promise<boolean> {
    const alert = await this.alert.create({
      header: titolo,
      message: messaggio,
      buttons: [
        { text: 'No', role: 'cancel' },
        { text: azione, role: 'destructive' },
      ],
    });
    await alert.present();
    const { role } = await alert.onDidDismiss();
    return role === 'destructive';
  }

  private ricarica(): Promise<void> {
    return this.caricaBollette(this.filtri());
  }

  private async caricaBollette(filtri: FiltriBollette): Promise<void> {
    const numero = ++this.richiesta;
    try {
      const bollette = await this.servizio.elenco(filtri);
      if (numero === this.richiesta) {
        this.bollette.set(bollette);
      }
    } catch (errore) {
      if (numero === this.richiesta) {
        this.bollette.set([]);
        await this.mostraErrore(errore);
      }
    }
  }

  private async caricaAnagrafiche(): Promise<void> {
    const abitazioneId = this.abitazioneCorrente.abitazioneId();
    try {
      const [utenze, modalita, categorie] = await Promise.all([
        this.utenzeService.elenco({ includiInattive: true }),
        this.modalitaService.elenco({ includiInattive: true }),
        this.categorieService.elenco({ includiInattive: true }),
      ]);
      if (abitazioneId !== this.abitazioneCorrente.abitazioneId()) {
        return; // Risposta arrivata dopo il cambio di abitazione.
      }
      this.utenze.set(utenze);
      this.modalita.set(modalita);
      this.categorie.set(categorie);
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  /**
   * Categoria in cui il server registrerà il pagamento: "Utenze" (uscita), o "Rimborsi utenze"
   * (entrata) per un conguaglio a credito. Le categorie di sistema sono una per tipo.
   */
  private categoriaDiSistema(bolletta: Bolletta): Categoria | undefined {
    const tipo = bolletta.importo < 0 ? 'Entrata' : 'Uscita';
    return this.categorie().find((c) => c.diSistema && c.tipo === tipo);
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    await this.mostraMessaggio(messaggioErrore(errore), 'danger');
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 4000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
