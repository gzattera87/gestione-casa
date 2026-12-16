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

export type TipoMovimento = 'Entrata' | 'Uscita' | 'Giroconto';

/** Una categoria è di entrata o di uscita, mai di giroconto. */
export type TipoCategoria = Exclude<TipoMovimento, 'Giroconto'>;

export type TipoModalita = 'Conto' | 'Carta' | 'Contanti' | 'PortafoglioDigitale' | 'Altro';

export interface Categoria {
  id: number;
  nome: string;
  tipo: TipoCategoria;
  icona: string | null;
  colore: string | null;
  ordine: number;
  /** Usata dalla logica dell'app (bollette): non si elimina e non cambia tipo. */
  diSistema: boolean;
  attiva: boolean;
  /** Modalità abituale, proposta nel nuovo movimento quando si sceglie la categoria. */
  modalitaPagamentoId: number | null;
  modalitaPagamentoNome: string | null;
  /** Fornitore abituale, proposto nel nuovo movimento quando si sceglie la categoria. */
  fornitoreId: number | null;
  fornitoreNome: string | null;
  /** Soglie di spesa: solo per le categorie di uscita, al massimo quattro. */
  soglie: SogliaSpesa[];
  /** Nasconde l'importo dei suoi movimenti nell'elenco della scheda Movimenti. */
  importoNascosto: boolean;
}

/** Body di creazione e modifica di una categoria. */
export interface CategoriaRichiesta {
  nome: string;
  tipo: TipoCategoria;
  icona: string | null;
  colore: string | null;
  ordine?: number | null;
  attiva?: boolean | null;
  /** Nulla = nessuna modalità abituale. */
  modalitaPagamentoId?: number | null;
  /** Nullo = nessun fornitore abituale. */
  fornitoreId?: number | null;
  /** Assente = falso. */
  importoNascosto?: boolean;
  /** Sostituisce l'elenco delle soglie; assente o null in modifica = invariate. */
  soglie?: SogliaSpesaRichiesta[] | null;
}

/** Periodo solare su cui si somma la spesa di una soglia. */
export type PeriodoSoglia = 'Mensile' | 'Annuale';

export interface SogliaSpesa {
  id: number;
  periodo: PeriodoSoglia;
  importo: number;
  /** 1–100: percentuale dell'importo da cui scatta l'avviso. */
  percentualeAvviso: number;
}

/** Soglia nel body della categoria: con `id` aggiorna quella esistente, senza la crea. */
export interface SogliaSpesaRichiesta {
  id?: number | null;
  periodo: PeriodoSoglia;
  importo: number;
  percentualeAvviso: number;
}

/** Soglia raggiunta dopo il salvataggio di un'uscita o il pagamento di una bolletta. */
export interface AvvisoSoglia {
  sogliaId: number;
  categoriaId: number;
  categoriaNome: string;
  periodo: PeriodoSoglia;
  /** Date ISO (yyyy-MM-dd), estremi inclusi. */
  inizioPeriodo: string;
  finePeriodo: string;
  importoSoglia: number;
  percentualeAvviso: number;
  speso: number;
  /** Speso / importo in percentuale, per difetto. */
  percentualeRaggiunta: number;
  superata: boolean;
}

export interface ModalitaPagamento {
  id: number;
  nome: string;
  tipo: TipoModalita;
  titolareUtenteId: number | null;
  titolareNome: string | null;
  /** Conto su cui la modalità muove i soldi (qualunque tipo); null = nessun conto, nessun saldo. */
  contoId: number | null;
  contoNome: string | null;
  /** Unico intestatario del conto collegato, se ne ha esattamente uno: pagatore proposto senza titolare. */
  intestatarioUnicoContoId: number | null;
  icona: string | null;
  ordine: number;
  predefinita: boolean;
  attiva: boolean;
  /** Per l'utente corrente: un'entrata con questa modalità sarebbe sua o condivisa. */
  utilizzabilePerEntrate: boolean;
}

/** Body di creazione e modifica di una modalità di pagamento. */
export interface ModalitaPagamentoRichiesta {
  nome: string;
  tipo: TipoModalita;
  titolareUtenteId: number | null;
  contoId: number | null;
  icona: string | null;
  ordine?: number | null;
  attiva?: boolean | null;
}

/** Intestatario di un conto (anche ex membro). */
export interface IntestatarioConto {
  utenteId: number;
  nome: string;
}

/**
 * Conto dell'abitazione (dove sono i soldi): senza intestatari è comune, con uno personale,
 * con più di uno cointestato. Il saldo somma i movimenti di tutte le modalità collegate.
 */
export interface Conto {
  id: number;
  nome: string;
  istituto: string | null;
  intestatari: IntestatarioConto[];
  saldoIniziale: number;
  /** Data ISO (yyyy-MM-dd). */
  dataSaldoIniziale: string | null;
  icona: string | null;
  ordine: number;
  attivo: boolean;
  /** Modalità collegate (sola lettura). */
  modalita: { id: number; nome: string; tipo: TipoModalita; attiva: boolean }[];
}

/** Body di creazione e modifica di un conto: in modifica gli intestatari sono sostituiti. */
export interface ContoRichiesta {
  nome: string;
  istituto: string | null;
  intestatariUtenteIds: number[];
  saldoIniziale: number;
  dataSaldoIniziale: string | null;
  icona: string | null;
  ordine?: number | null;
  /** `true` in modifica riattiva un conto disattivato. */
  attivo?: boolean | null;
}

export interface SaldoConto {
  id: number;
  nome: string;
  intestatari: IntestatarioConto[];
  saldo: number;
}

/** Risposta di GET /conti/saldi: conti attivi e totale. */
export interface SaldiConti {
  conti: SaldoConto[];
  totale: number;
}

/** Fornitore o esercente dell'abitazione (supermercato, negozio, gestore di luce/gas/internet...). */
export interface Fornitore {
  id: number;
  nome: string;
  note: string | null;
  attiva: boolean;
}

/** Body di creazione e modifica di un fornitore; `attiva: true` in modifica lo riattiva. */
export interface FornitoreRichiesta {
  nome: string;
  note: string | null;
  attiva?: boolean | null;
}

/** Classificazione configurabile delle utenze (es. "Spesa energetica"), distinta dalle categorie dei movimenti. */
export interface CategoriaUtenza {
  id: number;
  nome: string;
  attiva: boolean;
}

/** Body di creazione e modifica di una categoria utenza; `attiva: true` in modifica la riattiva. */
export interface CategoriaUtenzaRichiesta {
  nome: string;
  attiva?: boolean | null;
}

/** Elemento del body di riordino. */
export interface VoceOrdine {
  id: number;
  ordine: number;
}

export interface Movimento {
  id: number;
  tipo: TipoMovimento;
  /** Data ISO (yyyy-MM-dd). */
  data: string;
  importo: number;
  categoriaId: number | null;
  categoriaNome: string | null;
  /** Modalità usata; per il giroconto è l'origine. */
  modalitaPagamentoId: number;
  modalitaNome: string;
  modalitaDestinazioneId: number | null;
  modalitaDestinazioneNome: string | null;
  /** Fornitore di entrate e uscite; mai per i giroconti. */
  fornitoreId?: number | null;
  fornitoreNome?: string | null;
  /** Importo da mascherare nell'elenco (dalla categoria); assente nei mesi salvati prima del campo. */
  importoNascosto?: boolean;
  creatoDaUtenteId: number;
  creatoDaNome: string;
  descrizione: string | null;
  creatoIl: string;
  modificatoIl: string;
  /** Bolletta pagata con questo movimento: si gestisce dalla scheda Bollette. */
  bollettaId?: number | null;
  /** Saldo di una voce dare/avere: in sola lettura; assente nei mesi salvati prima del campo. */
  daDareAvere?: boolean;
  /** Soglie raggiunte: solo nella risposta di creazione e modifica (vuoto o assente altrove). */
  avvisiSoglia?: AvvisoSoglia[];
  /** Ricorrenza che ha generato il movimento (null per i movimenti inseriti a mano). */
  movimentoRicorrenteId?: number | null;
  ricorrenzaNome?: string | null;
  /** Ripartizione (solo uscite): pagatore, null = soldi comuni o uscita non ripartita. */
  pagatoDaUtenteId?: number | null;
  pagatoDaNome?: string | null;
  /** Null se l'uscita non entra nei conti tra i membri. */
  divisione?: DivisioneSpesa | null;
  quote?: QuotaMovimento[];
}

/** Body di creazione e modifica di un movimento. */
export interface MovimentoRichiesta {
  tipo: TipoMovimento;
  data: string;
  importo: number;
  categoriaId: number | null;
  modalitaPagamentoId: number;
  modalitaDestinazioneId: number | null;
  /** Fornitore opzionale di entrate e uscite; null per i giroconti. */
  fornitoreId?: number | null;
  descrizione: string | null;
  /** Assente = il server propone il titolare della modalità; `{ utenteId: null }` = soldi comuni. */
  pagatoDa?: PagatoDa;
  divisione?: DivisioneSpesa;
  /** Solo con la divisione personalizzata. */
  quote?: { utenteId: number; importo: number }[];
  /** UUID generato sul dispositivo: rende la creazione idempotente (ignorato in modifica). */
  chiaveClient?: string;
}

/** Risposta di GET /movimenti: i totali si riferiscono ai soli movimenti filtrati, giroconti esclusi. */
export interface MovimentiMese {
  anno: number;
  mese: number;
  movimenti: Movimento[];
  totaleEntrate: number;
  totaleUscite: number;
  saldo: number;
}

export interface FiltriMovimenti {
  tipo?: TipoMovimento | null;
  categoriaId?: number | null;
  modalitaId?: number | null;
  fornitoreId?: number | null;
  creatoDa?: number | null;
  testo?: string | null;
}

/** Unità di ripetizione: ogni N settimane, mesi o anni. */
export type FrequenzaRicorrenza = 'Settimanale' | 'Mensile' | 'Annuale';

/** Movimento ricorrente (affitto, abbonamenti, rate): i movimenti dovuti si registrano in automatico. */
export interface Ricorrenza {
  id: number;
  nome: string;
  tipo: TipoMovimento;
  importo: number;
  categoriaId: number | null;
  categoriaNome: string | null;
  modalitaPagamentoId: number;
  modalitaNome: string;
  modalitaDestinazioneId: number | null;
  modalitaDestinazioneNome: string | null;
  descrizione: string | null;
  frequenza: FrequenzaRicorrenza;
  /** Ogni quante settimane, mesi o anni (1–52). */
  intervallo: number;
  /** Date ISO (yyyy-MM-dd). */
  dataInizio: string;
  dataFine: string | null;
  /** Numero di movimenti da generare (le rate); alternativo a `dataFine`. */
  numeroOccorrenze: number | null;
  /** False = sospesa (o disattivata dopo l'eliminazione). */
  attiva: boolean;
  conclusa: boolean;
  prossimaData: string | null;
  /** Fino a tre date previste. */
  prossimeDate: string[];
  occorrenzeGenerate: number;
  /** Occorrenze dovute non registrate (es. di una ricorrenza sospesa). */
  arretrati: number;
  fornitoreId: number | null;
  fornitoreNome: string | null;
  /** Utenza collegata (solo uscite): ogni occorrenza registra una bolletta invece di un movimento. */
  utenzaId: number | null;
  utenzaNome: string | null;
}

/** Body di creazione e modifica di una ricorrenza. */
export interface RicorrenzaRichiesta {
  nome: string;
  tipo: TipoMovimento;
  importo: number;
  categoriaId: number | null;
  modalitaPagamentoId: number;
  modalitaDestinazioneId: number | null;
  descrizione: string | null;
  frequenza: FrequenzaRicorrenza;
  intervallo: number;
  dataInizio: string;
  dataFine: string | null;
  numeroOccorrenze: number | null;
  /** Mai insieme a `utenzaId`, mai per i giroconti. */
  fornitoreId?: number | null;
  /** Solo per le uscite; con l'utenza categoria e fornitore restano nulli. */
  utenzaId?: number | null;
}

/** Alla riattivazione: registrare gli arretrati o ripartire da oggi saltandoli. */
export type ArretratiRiattivazione = 'Registra' | 'Salta';

/** Risposta di POST /ricorrenze/esegui. */
export interface Esecuzione {
  movimentiCreati: number;
  /** Bollette registrate dalle ricorrenze collegate a un'utenza (anche se pagate in automatico). */
  bolletteCreate: number;
  ricorrenze: { id: number; nome: string; creati: number; avvisi: string[]; bolletteCreate: number }[];
}

export type TipoUtenza = 'Luce' | 'Gas' | 'Acqua' | 'Internet' | 'Telefono' | 'Rifiuti' | 'Condominio' | 'Altro';

export type UnitaMisura = 'Nessuna' | 'kWh' | 'Smc' | 'MetriCubi' | 'Litri';

export interface Utenza {
  id: number;
  nome: string;
  tipo: TipoUtenza;
  fornitoreId: number | null;
  fornitoreNome: string | null;
  /** POD, PDR, matricola. */
  codiceFornitura: string | null;
  unitaMisura: UnitaMisura;
  /** Modalità abituale, proposta al pagamento delle bollette. */
  modalitaPagamentoId: number | null;
  modalitaPagamentoNome: string | null;
  attiva: boolean;
  /** Addebito automatico (RID/SDD): le bollette generate dalle ricorrenze sono registrate già pagate. */
  pagamentoAutomatico: boolean;
  /** Categoria utenza facoltativa; assenti nei dati salvati prima della funzione. */
  categoriaUtenzaId?: number | null;
  categoriaUtenzaNome?: string | null;
}

/** Body di creazione e modifica di un'utenza. Unità nulla = quella proposta dal server per il tipo. */
export interface UtenzaRichiesta {
  nome: string;
  tipo: TipoUtenza;
  fornitoreId: number | null;
  codiceFornitura: string | null;
  unitaMisura: UnitaMisura | null;
  modalitaPagamentoId: number | null;
  attiva?: boolean | null;
  pagamentoAutomatico: boolean;
  categoriaUtenzaId?: number | null;
}

/** Calcolato dal server da scadenza e pagamento. "In scadenza" = entro 7 giorni. */
export type StatoBolletta = 'DaPagare' | 'InScadenza' | 'Scaduta' | 'Pagata';

export interface Bolletta {
  id: number;
  utenzaId: number;
  utenzaNome: string;
  utenzaTipo: TipoUtenza;
  unitaMisura: UnitaMisura;
  numeroDocumento: string | null;
  dataEmissione: string | null;
  periodoDal: string;
  periodoAl: string;
  consumo: number | null;
  /** Negativo per un conguaglio a credito. */
  importo: number;
  /** Conguaglio a debito o a credito; assente nei dati salvati prima della funzione. */
  conguaglio?: boolean;
  /** Parte dell'importo dovuta al conguaglio; null = l'intera bolletta. */
  quotaConguaglio?: number | null;
  dataScadenza: string;
  dataPagamento: string | null;
  movimentoId: number | null;
  modalitaPagamentoId: number | null;
  modalitaPagamentoNome: string | null;
  costoUnitario: number | null;
  stato: StatoBolletta;
  aCredito: boolean;
  creatoDaUtenteId: number;
  creatoDaNome: string;
  note: string | null;
  /** Avvisi non bloccanti, es. periodo sovrapposto (nel dettaglio, in creazione e in modifica). */
  avvisi: string[];
  /** Soglie raggiunte dal movimento di pagamento: solo nella risposta del pagamento. */
  avvisiSoglia?: AvvisoSoglia[];
  creatoIl: string;
  modificatoIl: string;
  /** Ricorrenza che ha generato la bolletta (null se inserita a mano). */
  movimentoRicorrenteId?: number | null;
  movimentoRicorrenteNome?: string | null;
}

/** Body di creazione e modifica di una bolletta. */
export interface BollettaRichiesta {
  utenzaId: number;
  periodoDal: string;
  periodoAl: string;
  importo: number;
  dataScadenza: string;
  consumo: number | null;
  numeroDocumento: string | null;
  dataEmissione: string | null;
  note: string | null;
  conguaglio?: boolean;
  quotaConguaglio?: number | null;
}

export interface PagamentoRichiesta {
  data: string;
  modalitaPagamentoId: number;
}

export interface FiltriBollette {
  utenzaId?: number | null;
  anno?: number | null;
  stato?: StatoBolletta | null;
}

/** Risposta di GET/PUT /api/v1/abitazioni/{id} e POST /api/v1/abitazioni. */
export interface AbitazioneDettaglio {
  id: number;
  nome: string;
  indirizzo: string | null;
  /** Ruolo dell'utente corrente. */
  ruolo: RuoloAbitazione;
  numeroMembri: number;
}

/** Body di creazione e modifica di un'abitazione. */
export interface AbitazioneRichiesta {
  nome: string;
  indirizzo: string | null;
}

export interface Membro {
  /** Id del membro (non dell'utente): si usa nelle rotte /membri/{id}. */
  id: number;
  utenteId: number;
  nome: string | null;
  email: string;
  ruolo: RuoloAbitazione;
  sonoIo: boolean;
}

export interface Invito {
  id: number;
  ruolo: RuoloAbitazione;
  /** Link da condividere: https://<app>/invito/<codice>. */
  link: string;
  scadeIl: string;
  creatoDaNome: string;
  creatoIl: string;
}

/** Risposta di GET /api/v1/inviti/{codice}. */
export interface AnteprimaInvito {
  abitazioneId: number;
  abitazioneNome: string;
  invitanteNome: string;
  ruolo: RuoloAbitazione;
  scadeIl: string;
  giaMembro: boolean;
}

/** GET /dashboard/spese: uscite dell'anno per mese e categoria (per data del movimento). */
export interface SpeseAnno {
  anno: number;
  /** Sempre 12 elementi, gennaio–dicembre. */
  mesi: MeseSpesa[];
  totale: number;
  totaleAnnoPrecedente: number;
  /** Categorie con uscite nell'anno, anche disattivate, per totale decrescente. */
  categorie: CategoriaRiepilogo[];
  membri: SpesaMembro[];
}

/** Entrate sue e condivise dell'utente corrente: stessa forma delle spese, senza i membri. */
export type EntrateAnno = Omit<SpeseAnno, 'membri'>;

export interface MeseSpesa {
  /** 1-12 */
  mese: number;
  totale: number;
  totaleAnnoPrecedente: number;
  categorie: { categoriaId: number; importo: number }[];
}

export interface CategoriaRiepilogo {
  id: number;
  nome: string;
  colore: string | null;
  icona: string | null;
  attiva: boolean;
  totale: number;
}

export interface SpesaMembro {
  utenteId: number;
  nome: string;
  /** False per chi ha lasciato l'abitazione. */
  membroAttuale: boolean;
  totale: number;
}

/** GET /dashboard/utenze: bollette ripartite sui mesi di competenza. */
export interface UtenzeAnno {
  anno: number;
  mesi: MeseUtenze[];
  totale: number;
  totaleAnnoPrecedente: number;
  utenze: UtenzaRiepilogo[];
  /** Categorie di utenza per totale decrescente, "Senza categoria" in coda. */
  categorie?: CategoriaUtenzaRiepilogo[];
}

export interface CategoriaUtenzaRiepilogo {
  /** null = "Senza categoria". */
  id: number | null;
  nome: string;
  totale: number;
  totaleAnnoPrecedente: number;
  /** Già compresi nei totali. */
  conguagli: number;
  conguagliAnnoPrecedente: number;
  mesi: { mese: number; totale: number; totaleAnnoPrecedente: number }[];
}

export interface MeseUtenze {
  mese: number;
  totale: number;
  totaleAnnoPrecedente: number;
  utenze: { utenzaId: number; importo: number }[];
}

export interface UtenzaRiepilogo {
  id: number;
  nome: string;
  tipo: TipoUtenza;
  attiva: boolean;
  totale: number;
  categoriaUtenzaId?: number | null;
}

/** GET /dashboard/costi-unitari: un punto per bolletta con consumo. */
export interface CostiUnitari {
  /** yyyy-MM */
  dal: string;
  /** yyyy-MM */
  al: string;
  serie: SerieCostoUnitario[];
}

export interface SerieCostoUnitario {
  utenzaId: number;
  nome: string;
  tipo: TipoUtenza;
  unitaMisura: UnitaMisura;
  punti: PuntoCostoUnitario[];
  categoriaUtenzaId?: number | null;
}

export interface PuntoCostoUnitario {
  bollettaId: number;
  periodoDal: string;
  periodoAl: string;
  consumo: number;
  importo: number;
  costoUnitario: number;
}

/** Come si divide un'uscita ripartita: secondo i pesi, solo del pagatore o con importi indicati. */
export type DivisioneSpesa = 'Quote' | 'Personale' | 'Personalizzata';

/** Peso di un membro attuale nella divisione predefinita, con la percentuale che ne risulta. */
export interface QuotaMembro {
  utenteId: number;
  nome: string;
  peso: number;
  percentuale: number;
}

/** GET /ripartizione: impostazioni della ripartizione delle spese. */
export interface ImpostazioniRipartizione {
  attiva: boolean;
  /** Data ISO da cui le uscite entrano nella ripartizione. */
  dal: string | null;
  /** Membri attuali, in ordine di utenteId. */
  quote: QuotaMembro[];
}

/** Body di PUT /ripartizione (solo Amministratore). */
export interface ImpostazioniRipartizioneRichiesta {
  attiva: boolean;
  dal: string | null;
  quote: { utenteId: number; peso: number }[];
}

/** Parte di un'uscita ripartita a carico di un membro. */
export interface QuotaMovimento {
  utenteId: number;
  nome: string;
  importo: number;
}

/** Pagatore indicato nel body: `utenteId` null = soldi comuni. */
export interface PagatoDa {
  utenteId: number | null;
}

export interface SaldoMembro {
  utenteId: number;
  nome: string;
  exMembro: boolean;
  pagato: number;
  dovuto: number;
  regolatoDato: number;
  regolatoRicevuto: number;
  /** Positivo: deve ricevere; negativo: deve dare. */
  saldo: number;
}

export interface Trasferimento {
  daUtenteId: number;
  daNome: string;
  aUtenteId: number;
  aNome: string;
  importo: number;
}

/** GET /ripartizione/saldi. */
export interface SaldiRipartizione {
  al: string | null;
  membri: SaldoMembro[];
  trasferimenti: Trasferimento[];
}

/** Uscita ripartita vista da una persona: `quota` è la sua parte. */
export interface UscitaRipartita {
  movimentoId: number;
  data: string;
  importo: number;
  categoriaNome: string | null;
  descrizione: string | null;
  pagatoDaUtenteId: number;
  pagatoDaNome: string;
  divisione: DivisioneSpesa;
  quota: number;
}

/** GET /ripartizione/dettaglio. */
export interface DettaglioRipartizione {
  utenteId: number;
  nome: string;
  anno: number;
  mese: number;
  uscite: UscitaRipartita[];
  pagato: number;
  dovuto: number;
}

/** Denaro dato da un membro a un altro per pareggiare i conti: non è un movimento. */
export interface Regolamento {
  id: number;
  daUtenteId: number;
  daNome: string;
  aUtenteId: number;
  aNome: string;
  importo: number;
  data: string;
  nota: string | null;
  creatoDaUtenteId: number;
  creatoDaNome: string;
  creatoIl: string;
  modificatoIl: string;
}

export interface RegolamentoRichiesta {
  daUtenteId: number;
  aUtenteId: number;
  importo: number;
  data: string;
  nota: string | null;
}

/** Dispositivo registrato per le notifiche (il token non viene mai restituito). */
export interface DispositivoNotifiche {
  id: number;
  piattaforma: 'Web' | 'Android' | 'Ios';
  descrizione: string | null;
  ultimoUsoIl: string;
}

export interface EsitoProva {
  inviati: number;
  falliti: number;
}

/** Preferenze di promemoria del membro corrente in un'abitazione. */
export interface PreferenzeNotifiche {
  promemoriaBollette: boolean;
  giorniPreavviso: 1 | 3 | 7;
}

/** Debito = devo io; Credito = mi devono. */
export type TipoVoceDareAvere = 'Debito' | 'Credito';

export type StatoVoceDareAvere = 'aperte' | 'saldate' | 'tutte';

/** Voce dare/avere: personale, la vede solo chi l'ha registrata. */
export interface VoceDareAvere {
  id: number;
  tipo: TipoVoceDareAvere;
  controparte: string;
  importo: number;
  /** Data ISO in cui è nato il debito o il credito. */
  data: string;
  descrizione: string | null;
  saldata: boolean;
  dataSaldo: string | null;
  modalitaSaldoId: number | null;
  modalitaSaldoNome: string | null;
  movimentoId: number | null;
  /** Voci saldate con lo stesso movimento: 0 se aperta, 1 se saldata da sola. */
  vociNelSaldo: number;
  /** Importo del movimento di saldo; null se aperta. */
  importoSaldo: number | null;
  /** Soglie raggiunte: solo nella risposta del saldo. */
  avvisiSoglia?: AvvisoSoglia[];
}

/** Risposta di GET /dare-avere: i totali sono sempre quelli delle voci aperte. */
export interface ElencoDareAvere {
  voci: VoceDareAvere[];
  totali: { debiti: number; crediti: number; saldo: number };
}

export interface VoceDareAvereRichiesta {
  tipo: TipoVoceDareAvere;
  controparte: string;
  importo: number;
  data: string;
  descrizione: string | null;
}

export interface SaldoRichiesta {
  data: string;
  modalitaPagamentoId: number;
}

/** Saldo di più voci dello stesso tipo e controparte con un solo movimento. */
export interface SaldoGruppoRichiesta extends SaldoRichiesta {
  vociIds: number[];
}

export interface SaldoGruppo {
  voci: VoceDareAvere[];
  avvisiSoglia: AvvisoSoglia[];
}

/** Cosa annullare di un saldo raggruppato: tutte le sue voci o solo quella indicata. */
export type AmbitoAnnullamento = 'gruppo' | 'voce';

/** Categorie dei movimenti generati dal saldo. */
export interface ImpostazioniDareAvere {
  categoriaDebitiId: number | null;
  categoriaDebitiNome: string | null;
  categoriaDebitiAttiva: boolean | null;
  categoriaCreditiId: number | null;
  categoriaCreditiNome: string | null;
  categoriaCreditiAttiva: boolean | null;
}

export interface ImpostazioniDareAvereRichiesta {
  categoriaDebitiId: number | null;
  categoriaCreditiId: number | null;
}

export interface ListaSpesaRiepilogo {
  id: number;
  nome: string;
  daAcquistare: number;
  totale: number;
}

export interface ArticoloSpesa {
  id: number;
  nome: string;
  quantita: string | null;
  nota: string | null;
  acquistato: boolean;
  acquistatoIl: string | null;
  acquistatoDaNome: string | null;
  creatoDaNome: string;
}

/** Articoli nell'ordine da mostrare: da acquistare, poi acquistati dal più recente. */
export interface ListaSpesa {
  id: number;
  nome: string;
  articoli: ArticoloSpesa[];
}

export interface ArticoloSpesaRichiesta {
  nome: string;
  quantita: string | null;
  nota: string | null;
}
