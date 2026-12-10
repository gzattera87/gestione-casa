using Casa.Domain;
using Casa.Domain.Contesto;
using Microsoft.EntityFrameworkCore;

namespace Casa.Infrastructure.Ripartizione;

/// <summary>Pagatore indicato dal client: <c>UtenteId</c> null = spesa pagata con soldi comuni.</summary>
public sealed record PagatoDaRichiesta(int? UtenteId);

/// <summary>Importo a carico di un membro in una divisione personalizzata.</summary>
public sealed record QuotaRichiesta(int UtenteId, decimal Importo);

/// <summary>
/// Dati di ripartizione inviati con un'uscita. <see cref="PagatoDa"/> null (campo assente) significa
/// "applica la proposta": titolare della modalità o unico intestatario del suo conto, se membro attuale, altrimenti nessuno.
/// </summary>
public sealed record DatiRipartizione(
    PagatoDaRichiesta? PagatoDa = null,
    DivisioneSpesa? Divisione = null,
    IReadOnlyList<QuotaRichiesta>? Quote = null)
{
    public static readonly DatiRipartizione Proposta = new();
}

/// <summary>
/// Calcola pagatore, divisione e quote di un movimento al salvataggio. Le quote restano quelle
/// fissate finché non cambiano importo, data, pagatore o divisione: cambiare i pesi non riscrive il passato.
/// Il movimento deve essere tracciato, con <see cref="Movimento.Quote"/> caricate se esiste già.
/// Scoped: impostazioni e membri sono letti una volta per richiesta.
/// </summary>
public sealed class RipartizioneMovimenti(CasaDbContext db, IAbitazioneCorrente abitazioneCorrente)
{
    private Contesto? _contesto;

    /// <summary>Applica la ripartizione al movimento; restituisce gli errori di validazione (vuoto se ok).</summary>
    public async Task<Dictionary<string, string[]>> ApplicaAsync(
        Movimento movimento, DatiRipartizione? richiesta, CancellationToken ct)
    {
        richiesta ??= DatiRipartizione.Proposta;
        var errori = new Dictionary<string, string[]>();
        var contesto = await ContestoAsync(ct);
        if (movimento.AbitazioneId == 0)
        {
            movimento.AbitazioneId = abitazioneCorrente.Id;
        }

        var entry = db.Entry(movimento);
        var nuovo = entry.State is EntityState.Added or EntityState.Detached;
        int? pagatoreSalvato = nuovo ? null : entry.Property(m => m.PagatoDaUtenteId).OriginalValue;

        if (movimento.Tipo != TipoMovimento.Uscita || !contesto.Attiva)
        {
            Escludi(movimento, pagatoreDaTenere: null);
            return errori;
        }

        // Pagatore: indicato (membro attuale, o in modifica il pagatore già salvato) oppure proposto.
        int? pagatore;
        if (richiesta.PagatoDa is { } indicato)
        {
            pagatore = indicato.UtenteId;
            if (pagatore is { } id && !contesto.Membri.Contains(id) && id != pagatoreSalvato)
            {
                errori["pagatoDa"] = ["Il pagatore deve essere un membro dell'abitazione."];
                return errori;
            }
        }
        else
        {
            pagatore = await PropostaAsync(movimento.ModalitaPagamentoId, ct);
        }

        if (pagatore is null || movimento.Data < contesto.Dal)
        {
            Escludi(movimento, pagatore);
            return errori;
        }

        var divisione = richiesta.Divisione ?? (nuovo ? null : entry.Property(m => m.Divisione).OriginalValue) ?? DivisioneSpesa.Quote;
        var invariato = !nuovo
            && richiesta.Quote is null
            && movimento.Quote.Count > 0
            && pagatore == pagatoreSalvato
            && divisione == entry.Property(m => m.Divisione).OriginalValue
            && movimento.Importo == entry.Property(m => m.Importo).OriginalValue
            && movimento.Data == entry.Property(m => m.Data).OriginalValue;

        movimento.PagatoDaUtenteId = pagatore;
        movimento.Divisione = divisione;
        if (invariato)
        {
            return errori;
        }

        IReadOnlyList<QuotaUtente> quote;
        switch (divisione)
        {
            case DivisioneSpesa.Personale:
                quote = CalcoloQuote.Personale(movimento.Importo, pagatore.Value);
                break;

            case DivisioneSpesa.Personalizzata:
                var indicate = richiesta.Quote?.Select(q => new QuotaUtente(q.UtenteId, q.Importo)).ToList()
                    ?? movimento.Quote.Select(q => new QuotaUtente(q.UtenteId, q.Importo)).ToList();
                var giaPresenti = movimento.Quote.Select(q => q.UtenteId).ToHashSet();
                if (indicate.Any(q => !contesto.Membri.Contains(q.UtenteId) && !giaPresenti.Contains(q.UtenteId)))
                {
                    errori["quote"] = ["Le quote devono essere di membri dell'abitazione."];
                    return errori;
                }
                if (CalcoloQuote.VerificaPersonalizzate(movimento.Importo, indicate) is { } errore)
                {
                    errori["quote"] = [errore];
                    return errori;
                }
                quote = indicate.Where(q => q.Importo > 0).ToList();
                break;

            default:
                if (contesto.Pesi.All(p => p.Peso == 0))
                {
                    errori["divisione"] = ["Nessun membro ha un peso maggiore di zero: correggere le quote della ripartizione."];
                    return errori;
                }
                quote = CalcoloQuote.InParti(movimento.Importo, contesto.Pesi);
                break;
        }

        SostituisciQuote(movimento, quote);
        return errori;
    }

    /// <summary>
    /// Titolare della modalità o, se non ne ha, unico intestatario del conto collegato; solo se è un
    /// membro attuale, altrimenti nessuno (soldi comuni). Stessa regola di <c>divisione.ts</c> nel frontend.
    /// </summary>
    private async Task<int?> PropostaAsync(int modalitaId, CancellationToken ct)
    {
        var proposto = await db.ModalitaPagamento.AsNoTracking()
            .Where(m => m.Id == modalitaId)
            .Select(m => m.TitolareUtenteId
                ?? (m.Conto != null && m.Conto.Intestatari.Count == 1
                    ? (int?)m.Conto.Intestatari.First().UtenteId
                    : null))
            .SingleOrDefaultAsync(ct);
        return proposto is { } id && (await ContestoAsync(ct)).Membri.Contains(id) ? id : null;
    }

    /// <summary>Il movimento resta fuori dai saldi; il pagatore si conserva solo per le uscite.</summary>
    private static void Escludi(Movimento movimento, int? pagatoreDaTenere)
    {
        movimento.PagatoDaUtenteId = movimento.Tipo == TipoMovimento.Uscita ? pagatoreDaTenere : null;
        movimento.Divisione = null;
        movimento.Quote.Clear();
    }

    /// <summary>Aggiorna le righe esistenti per utente, aggiunge le nuove e toglie le altre (UNIQUE MovimentoId, UtenteId).</summary>
    private static void SostituisciQuote(Movimento movimento, IReadOnlyList<QuotaUtente> quote)
    {
        var nuove = quote.ToDictionary(q => q.UtenteId, q => q.Importo);
        movimento.Quote.RemoveAll(q => !nuove.ContainsKey(q.UtenteId));
        foreach (var (utenteId, importo) in nuove)
        {
            if (movimento.Quote.SingleOrDefault(q => q.UtenteId == utenteId) is { } esistente)
            {
                esistente.Importo = importo;
            }
            else
            {
                movimento.Quote.Add(new QuotaMovimento
                {
                    AbitazioneId = movimento.AbitazioneId,
                    UtenteId = utenteId,
                    Importo = importo,
                });
            }
        }
    }

    private async Task<Contesto> ContestoAsync(CancellationToken ct)
    {
        if (_contesto is not null)
        {
            return _contesto;
        }

        var abitazioneId = abitazioneCorrente.Id;
        var impostazioni = await db.Abitazioni.AsNoTracking()
            .Where(a => a.Id == abitazioneId)
            .Select(a => new { a.RipartizioneAttiva, a.RipartizioneDal })
            .SingleAsync(ct);
        var pesi = await PesiMembri.CorrentiAsync(db, abitazioneId, ct);

        return _contesto = new Contesto(
            impostazioni.RipartizioneAttiva,
            impostazioni.RipartizioneDal ?? DateOnly.MinValue,
            pesi.Select(p => p.UtenteId).ToHashSet(),
            pesi.Select(p => new PesoUtente(p.UtenteId, p.Peso)).ToList());
    }

    private sealed record Contesto(bool Attiva, DateOnly Dal, HashSet<int> Membri, List<PesoUtente> Pesi);
}
