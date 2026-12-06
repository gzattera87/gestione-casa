export type RuoloAbitazione = 'Amministratore' | 'Membro';

export interface AbitazioneUtente {
  id: number;
  nome: string;
  ruolo: RuoloAbitazione;
}

/** Risposta di GET /api/v1/me. */
export interface Me {
  id: number;
  email: string;
  nomeVisualizzato: string | null;
  abitazioni: AbitazioneUtente[];
}
