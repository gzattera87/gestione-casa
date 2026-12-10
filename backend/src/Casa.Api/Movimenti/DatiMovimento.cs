using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Movimenti;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Movimenti;

/// <summary>Dati di un movimento comuni al movimento e al movimento ricorrente (senza la data).</summary>
public interface IDatiMovimento
{
    TipoMovimento Tipo { get; }
    decimal Importo { get; }
    int? CategoriaId { get; }

    /// <summary>Modalità usata; per il giroconto è l'origine.</summary>
    int ModalitaPagamentoId { get; }

    int? ModalitaDestinazioneId { get; }

    /// <summary>Fornitore opzionale di entrate e uscite; mai per i giroconti.</summary>
    int? FornitoreId { get; }

    string? Descrizione { get; }

    /// <summary>Utenza collegata (solo ricorrenze): sostituisce la categoria.</summary>
    int? UtenzaId => null;
}

/// <summary>Regole di forma dei dati del movimento, incluse con <c>Include</c> nei validatori delle richieste.</summary>
public sealed class DatiMovimentoValidator : AbstractValidator<IDatiMovimento>
{
    public DatiMovimentoValidator()
    {
        RuleFor(r => r.Tipo).IsInEnum();
        RuleFor(r => r.Importo)
            .GreaterThan(0).WithMessage("L'importo deve essere maggiore di zero.")
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("L'importo ha al massimo 10 cifre intere e 2 decimali.");
        RuleFor(r => r.ModalitaPagamentoId).GreaterThan(0).WithMessage("La modalità di pagamento è obbligatoria.");
        RuleFor(r => r.Descrizione).MaximumLength(Movimento.LunghezzaDescrizione);

        When(r => r.Tipo is TipoMovimento.Entrata or TipoMovimento.Uscita, () =>
        {
            RuleFor(r => r.CategoriaId).NotNull().When(r => r.UtenzaId is null).WithMessage("La categoria è obbligatoria.");
            RuleFor(r => r.ModalitaDestinazioneId).Null().WithMessage("Solo un giroconto ha una modalità di destinazione.");
        });

        When(r => r.Tipo == TipoMovimento.Giroconto, () =>
        {
            RuleFor(r => r.CategoriaId).Null().WithMessage("Un giroconto non ha categoria.");
            RuleFor(r => r.FornitoreId).Null().WithMessage("Un giroconto non ha fornitore.");
            RuleFor(r => r.ModalitaDestinazioneId)
                .NotNull().WithMessage("La modalità di destinazione è obbligatoria.")
                .NotEqual(r => r.ModalitaPagamentoId).WithMessage("Origine e destinazione devono essere diverse.");
        });
    }
}

/// <summary>Anagrafiche già associate al dato in modifica: restano accettate anche se disattivate.</summary>
public sealed record AnagraficheAssociate(
    int? CategoriaId, int? ModalitaPagamentoId, int? ModalitaDestinazioneId, int? FornitoreId = null)
{
    public static readonly AnagraficheAssociate Nessuna = new(null, null, null);
}

public static class VerificheMovimento
{
    /// <summary>
    /// Le anagrafiche devono esistere nell'abitazione corrente (il filtro globale esclude le altre),
    /// la categoria deve essere del tipo del movimento ed entrambe devono essere attive.
    /// In modifica si accetta un'anagrafica disattivata se è quella già associata.
    /// Con <paramref name="utenteId"/> un'entrata richiede anche una modalità sua o condivisa
    /// (vedi <see cref="VisibilitaEntrate"/>), anche se è quella già associata.
    /// </summary>
    public static async Task<Dictionary<string, string[]>> VerificaRiferimentiAsync(
        this CasaDbContext db, IDatiMovimento richiesta, AnagraficheAssociate associate, CancellationToken ct, int? utenteId = null)
    {
        var errori = new Dictionary<string, string[]>();

        if (richiesta.CategoriaId is { } categoriaId)
        {
            var categoria = await db.Categorie.AsNoTracking()
                .Where(c => c.Id == categoriaId)
                .Select(c => new { c.Tipo, c.Attiva })
                .SingleOrDefaultAsync(ct);
            if (categoria is null)
            {
                errori["categoriaId"] = ["La categoria non esiste in questa abitazione."];
            }
            else if (categoria.Tipo != richiesta.Tipo)
            {
                errori["categoriaId"] = [$"La categoria è di tipo {categoria.Tipo}, il movimento di tipo {richiesta.Tipo}."];
            }
            else if (!categoria.Attiva && associate.CategoriaId != categoriaId)
            {
                errori["categoriaId"] = ["La categoria è disattivata."];
            }
        }

        int?[] modalitaAssociate = [associate.ModalitaPagamentoId, associate.ModalitaDestinazioneId];
        await VerificaModalitaAsync(db, "modalitaPagamentoId", richiesta.ModalitaPagamentoId, modalitaAssociate, errori, ct);
        if (utenteId is { } utente && richiesta.Tipo == TipoMovimento.Entrata && !errori.ContainsKey("modalitaPagamentoId")
            && !await db.ModalitaPagamento.Where(VisibilitaEntrate.ModalitaPerEntrate(utente))
                .AnyAsync(m => m.Id == richiesta.ModalitaPagamentoId, ct))
        {
            errori["modalitaPagamentoId"] = ["La modalità di pagamento è di un altro membro: non puoi registrarvi entrate."];
        }
        if (richiesta.ModalitaDestinazioneId is { } destinazioneId)
        {
            await VerificaModalitaAsync(db, "modalitaDestinazioneId", destinazioneId, modalitaAssociate, errori, ct);
        }

        if (await db.ErroreFornitoreAsync(richiesta.FornitoreId, associate.FornitoreId, ct, richiesta.Tipo) is { } erroreFornitore)
        {
            errori[VerificheFornitore.Campo] = [erroreFornitore];
        }

        return errori;
    }

    private static async Task VerificaModalitaAsync(
        CasaDbContext db,
        string campo,
        int modalitaId,
        int?[] giaAssociate,
        Dictionary<string, string[]> errori,
        CancellationToken ct)
    {
        var attiva = await db.ModalitaPagamento.AsNoTracking()
            .Where(m => m.Id == modalitaId)
            .Select(m => (bool?)m.Attiva)
            .SingleOrDefaultAsync(ct);
        if (attiva is null)
        {
            errori[campo] = ["La modalità di pagamento non esiste in questa abitazione."];
        }
        else if (attiva == false && !giaAssociate.Contains(modalitaId))
        {
            errori[campo] = ["La modalità di pagamento è disattivata."];
        }
    }

    /// <summary>Descrizione senza spazi ai lati, null se vuota.</summary>
    public static string? PulisciDescrizione(string? descrizione) =>
        string.IsNullOrWhiteSpace(descrizione) ? null : descrizione.Trim();
}
