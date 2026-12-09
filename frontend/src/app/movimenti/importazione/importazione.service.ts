import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { AbitazioneCorrenteService } from '../../core/abitazione-corrente.service';
import type { TipoCategoria } from '../../core/modelli';

export type StatoRigaImportazione = 'Valida' | 'Errore' | 'PossibileDuplicato';

/** Dati di una riga pronta per la registrazione: l'anteprima li restituisce, la conferma li rinvia. */
export interface DatiImportazione {
  /** Data ISO (yyyy-MM-dd). */
  data: string;
  tipo: TipoCategoria;
  importo: number;
  categoriaId: number;
  modalitaPagamentoId: number;
  fornitoreId: number | null;
  descrizione: string | null;
  /** Numero della riga nel file. */
  riga: number | null;
}

export interface RigaAnteprima {
  riga: number;
  stato: StatoRigaImportazione;
  errori: string[];
  data: string | null;
  tipo: TipoCategoria | null;
  importo: number | null;
  categoria: string | null;
  modalita: string | null;
  fornitore: string | null;
  descrizione: string | null;
  /** Null se la riga è in errore. */
  dati: DatiImportazione | null;
}

export interface AnteprimaImportazione {
  righe: RigaAnteprima[];
  totali: { entrate: number; uscite: number };
  righeErrore: number;
}

export interface EsitoImportazione {
  creati: number;
}

export const NOME_FILE_MODELLO = 'modello-movimenti.xlsx';

/** Importazione di movimenti da Excel: /api/v1/abitazioni/{id}/importazioni. */
@Injectable({ providedIn: 'root' })
export class ImportazioneService {
  private readonly http = inject(HttpClient);
  private readonly abitazione = inject(AbitazioneCorrenteService);

  /** Scarica il modello con il token di autenticazione e lo salva sul dispositivo. */
  async scaricaModello(): Promise<void> {
    const file = await firstValueFrom(this.http.get(this.url('modello'), { responseType: 'blob' }));
    this.salva(file, NOME_FILE_MODELLO);
  }

  /** Legge e valida il file senza registrare nulla. */
  anteprima(file: File): Promise<AnteprimaImportazione> {
    const corpo = new FormData();
    corpo.append('file', file, file.name);
    return firstValueFrom(this.http.post<AnteprimaImportazione>(this.url('anteprima'), corpo));
  }

  /** Registra le righe in un'unica transazione: se una non è valida, nessuna viene salvata. */
  conferma(righe: DatiImportazione[]): Promise<EsitoImportazione> {
    return firstValueFrom(this.http.post<EsitoImportazione>(this.url('conferma'), { righe }));
  }

  /** Salvataggio del blob come download del browser. */
  salva(file: Blob, nome: string): void {
    const indirizzo = URL.createObjectURL(file);
    const link = document.createElement('a');
    link.href = indirizzo;
    link.download = nome;
    link.click();
    setTimeout(() => URL.revokeObjectURL(indirizzo));
  }

  private url(percorso: string): string {
    return this.abitazione.urlApi(`importazioni/${percorso}`);
  }
}
