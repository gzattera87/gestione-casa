import { Component, effect, inject, signal } from '@angular/core';
import {
  AlertController,
  IonBackButton,
  IonButtons,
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
  IonSkeletonText,
  IonText,
  IonTitle,
  IonToolbar,
  ModalController,
  ToastController,
} from '@ionic/angular';
import { addIcons } from 'ionicons';
import { add, pause, play, playSkipForward, receipt, repeat, trash } from 'ionicons/icons';

import { AbitazioneCorrenteService } from '../core/abitazione-corrente.service';
import { messaggioErrore } from '../core/errori';
import type {
  ArretratiRiattivazione,
  Categoria,
  Fornitore,
  ModalitaPagamento,
  Ricorrenza,
  Utenza,
} from '../core/modelli';
import { scriviImporto } from '../movimenti/importi';
import { dataBreve, testoRipetizione } from '../shared/calendario-ricorrenza';
import { serveConnessione } from '../shared/serve-connessione';

import { CategorieService } from './categorie.service';
import { FornitoriService } from './fornitori.service';
import { ModalitaPagamentoService } from './modalita-pagamento.service';
import { RicorrenzaModaleComponent } from './ricorrenza-modale.component';
import { RicorrenzeService } from './ricorrenze.service';
import { UtenzeService } from './utenze.service';

/**
 * Impostazioni → Movimenti ricorrenti: elenco con ripetizione, prossima data e stato;
 * crea, modifica, salta la prossima, sospendi, riattiva (con scelta sugli arretrati), elimina.
 */
@Component({
  selector: 'app-ricorrenze',
  templateUrl: 'ricorrenze.page.html',
  styleUrls: ['anagrafiche.page.scss'],
  imports: [
    IonHeader,
    IonToolbar,
    IonTitle,
    IonButtons,
    IonBackButton,
    IonContent,
    IonList,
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
  ],
})
export class RicorrenzePage {
  private readonly servizio = inject(RicorrenzeService);
  private readonly categorieService = inject(CategorieService);
  private readonly modalitaService = inject(ModalitaPagamentoService);
  private readonly fornitoriService = inject(FornitoriService);
  private readonly utenzeService = inject(UtenzeService);
  private readonly abitazioneCorrente = inject(AbitazioneCorrenteService);
  private readonly modali = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly ricorrenze = signal<Ricorrenza[] | null>(null);
  private readonly categorie = signal<Categoria[]>([]);
  private readonly modalita = signal<ModalitaPagamento[]>([]);

  constructor() {
    addIcons({ add, trash, pause, play, playSkipForward, receipt, repeat });

    effect(() => {
      if (this.abitazioneCorrente.abitazioneId() !== null) {
        void this.carica();
      }
    });
  }

  async carica(): Promise<void> {
    try {
      const [ricorrenze, categorie, modalita] = await Promise.all([
        this.servizio.elenco({ includiInattive: true }),
        this.categorieService.elenco({ includiInattive: true }),
        this.modalitaService.elenco({ includiInattive: true }),
      ]);
      this.ricorrenze.set(ricorrenze);
      this.categorie.set(categorie);
      this.modalita.set(modalita);
    } catch (errore) {
      this.ricorrenze.set([]);
      await this.mostraErrore(errore);
    }
  }

  /** "750,00 € · ogni mese il 5 · prossima 05/03/2027". */
  dettaglio(r: Ricorrenza): string {
    const parti = [`${scriviImporto(r.importo)} €`, testoRipetizione(r)];
    if (r.prossimaData) {
      parti.push(`prossima ${dataBreve(r.prossimaData)}`);
    }
    return parti.join(' · ');
  }

  /** Riga completa dell'elenco: "Affitto · 750,00 € · ogni mese il 5 · prossima 05/03/2027". */
  riepilogo(r: Ricorrenza): string {
    return `${r.nome} · ${this.dettaglio(r)}`;
  }

  /** Attiva, sospesa, conclusa; per le rate "rata 7 di 24" (l'ultima registrata). */
  stato(r: Ricorrenza): string {
    if (r.conclusa) {
      return 'Conclusa';
    }
    if (!r.attiva) {
      return r.arretrati > 0 ? `Sospesa · ${r.arretrati} da registrare` : 'Sospesa';
    }
    if (r.numeroOccorrenze) {
      return `Rata ${r.occorrenzeGenerate} di ${r.numeroOccorrenze}`;
    }
    return 'Attiva';
  }

  async apri(ricorrenza?: Ricorrenza): Promise<void> {
    if (await serveConnessione(this.toast)) {
      return;
    }
    // Letti all'apertura (anche disattivati): possono essere appena stati creati nelle altre pagine.
    // Caricati a parte: se uno dei due fallisce il modale ha comunque l'altro.
    const [fornitori, utenze] = await Promise.all([
      this.fornitoriService
        .elenco({ includiInattive: true })
        .catch((errore: unknown) => this.elencoVuoto<Fornitore>(errore)),
      this.utenzeService.elenco({ includiInattive: true }).catch((errore: unknown) => this.elencoVuoto<Utenza>(errore)),
    ]);
    const modale = await this.modali.create({
      component: RicorrenzaModaleComponent,
      componentProps: {
        ricorrenza: ricorrenza ?? null,
        categorie: this.categorie(),
        modalita: this.modalita(),
        fornitori,
        utenze,
      },
    });
    await modale.present();
    const { role } = await modale.onWillDismiss();
    if (role === 'salvato') {
      await this.carica();
    }
  }

  async salta(r: Ricorrenza, sliding?: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding?.close();
    await this.esegui(async () => {
      const dopo = await this.servizio.salta(r.id);
      return dopo.prossimaData
        ? `"${r.nome}": prossima data ${dataBreve(dopo.prossimaData)}.`
        : `"${r.nome}" è conclusa.`;
    });
  }

  async sospendi(r: Ricorrenza, sliding?: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding?.close();
    await this.esegui(async () => {
      await this.servizio.sospendi(r.id);
      return `"${r.nome}" sospesa: non verranno registrati movimenti.`;
    });
  }

  /** Con occorrenze arretrate chiede se registrarle o ripartire da oggi. */
  async riattiva(r: Ricorrenza, sliding?: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding?.close();
    const arretrati = r.arretrati > 0 ? await this.sceltaArretrati(r) : 'Registra';
    if (!arretrati) {
      return;
    }
    await this.esegui(async () => {
      const dopo = await this.servizio.riattiva(r.id, arretrati);
      const registrati = dopo.occorrenzeGenerate - r.occorrenzeGenerate;
      return registrati > 0
        ? `"${r.nome}" riattivata: ${registrati === 1 ? 'registrato 1 movimento' : `registrati ${registrati} movimenti`}.`
        : `"${r.nome}" riattivata.`;
    });
  }

  async elimina(r: Ricorrenza, sliding?: IonItemSliding): Promise<void> {
    if (await serveConnessione(this.toast, sliding)) {
      return;
    }
    await sliding?.close();
    await this.esegui(async () => {
      const disattivata = await this.servizio.elimina(r.id);
      return disattivata
        ? `"${r.nome}" ha già registrato movimenti: è stata disattivata e i movimenti restano.`
        : `"${r.nome}" eliminata.`;
    });
  }

  private async sceltaArretrati(r: Ricorrenza): Promise<ArretratiRiattivazione | null> {
    const occorrenze = r.arretrati === 1 ? '1 occorrenza' : `${r.arretrati} occorrenze`;
    const alert = await this.alert.create({
      header: `Riattivare "${r.nome}"?`,
      message: `Durante la sospensione sono scadute ${occorrenze}.`,
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Riparti da oggi', role: 'Salta' },
        { text: 'Registra arretrati', role: 'Registra' },
      ],
    });
    await alert.present();
    const { role } = await alert.onDidDismiss();
    return role === 'Registra' || role === 'Salta' ? role : null;
  }

  /** Esegue un'azione, ricarica l'elenco e mostra il messaggio restituito (o l'errore). */
  private async esegui(azione: () => Promise<string>): Promise<void> {
    try {
      const messaggio = await azione();
      await this.carica();
      await this.mostraMessaggio(messaggio);
    } catch (errore) {
      await this.mostraErrore(errore);
    }
  }

  private async elencoVuoto<T>(errore: unknown): Promise<T[]> {
    await this.mostraErrore(errore);
    return [];
  }

  private async mostraErrore(errore: unknown): Promise<void> {
    await this.mostraMessaggio(messaggioErrore(errore), 'danger');
  }

  private async mostraMessaggio(messaggio: string, colore?: string): Promise<void> {
    const toast = await this.toast.create({ message: messaggio, duration: 3000, color: colore, position: 'bottom' });
    await toast.present();
  }
}
