using Casa.Api.Abitazioni;
using Casa.Api.Comune;
using Casa.Domain;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Importazioni;

/// <summary>Dati di una riga pronta per essere registrata: l'anteprima li restituisce, la conferma li rivalida.</summary>
public sealed record DatiImportazione(
    DateOnly Data,
    TipoMovimento Tipo,
    decimal Importo,
    int CategoriaId,
    int ModalitaPagamentoId,
    int? FornitoreId,
    string? Descrizione,
    int? Riga = null);

public enum StatoRigaImportazione { Valida, Errore, PossibileDuplicato }

/// <summary>Riga dell'anteprima: campi di visualizzazione (come nel file) e, se valida, i dati da confermare.</summary>
public sealed record RigaAnteprimaDto(
    int Riga,
    StatoRigaImportazione Stato,
    List<string> Errori,
    DateOnly? Data,
    TipoMovimento? Tipo,
    decimal? Importo,
    string? Categoria,
    string? Modalita,
    string? Fornitore,
    string? Descrizione,
    DatiImportazione? Dati);

public sealed record TotaliImportazione(decimal Entrate, decimal Uscite);

public sealed record AnteprimaImportazioneDto(List<RigaAnteprimaDto> Righe, TotaliImportazione Totali, int RigheErrore);

public sealed record ConfermaImportazioneRichiesta(List<DatiImportazione> Righe);

public sealed record EsitoImportazioneDto(int Creati);

public sealed class ConfermaImportazioneValidator : AbstractValidator<ConfermaImportazioneRichiesta>
{
    public ConfermaImportazioneValidator()
    {
        RuleFor(r => r.Righe)
            .NotEmpty().WithMessage("Selezionare almeno una riga da importare.")
            .Must(r => r is null || r.Count <= GeneratoreModello.RigheMassime)
            .WithMessage($"Si importano al massimo {GeneratoreModello.RigheMassime} righe alla volta.");
    }
}

/// <summary>Importazione di movimenti da un modello Excel: modello, anteprima senza effetti, conferma tutto-o-niente.</summary>
public sealed class ImportazioneEndpoints : IModuloAbitazione
{
    public const string ContentTypeXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string NomeFileModello = "modello-movimenti.xlsx";

    // Poco sopra il limite del file, così una richiesta enorme è rifiutata con 413 senza essere letta.
    public const long LimiteRichiesta = LettoreModello.DimensioneMassima + 64 * 1024;

    public void Map(RouteGroupBuilder abitazione)
    {
        var importazioni = abitazione.MapGroup("/importazioni").WithTags("Importazioni");

        importazioni.MapGet("/modello", Modello).WithName("GetModelloImportazione");
        importazioni.MapPost("/anteprima", Anteprima)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(LimiteRichiesta))
            .WithName("PostAnteprimaImportazione");
        importazioni.MapPost("/conferma", Conferma)
            .Valida<ConfermaImportazioneRichiesta>()
            .WithName("PostConfermaImportazione");
    }

    private static async Task<FileContentHttpResult> Modello(CasaDbContext db, CancellationToken ct)
    {
        var categorie = await db.Categorie.AsNoTracking()
            .Where(c => c.Attiva && (c.Tipo == TipoMovimento.Entrata || c.Tipo == TipoMovimento.Uscita))
            .OrderBy(c => c.Ordine).ThenBy(c => c.Nome)
            .Select(c => new { c.Nome, c.Tipo })
            .ToListAsync(ct);
        var modalita = await db.ModalitaPagamento.AsNoTracking().Where(m => m.Attiva)
            .OrderBy(m => m.Ordine).ThenBy(m => m.Nome).Select(m => m.Nome).ToListAsync(ct);
        var fornitori = await db.Fornitori.AsNoTracking().Where(f => f.Attiva)
            .OrderBy(f => f.Nome).Select(f => f.Nome).ToListAsync(ct);

        var contenuto = GeneratoreModello.Genera(new ElenchiModello(
            categorie.Where(c => c.Tipo == TipoMovimento.Entrata).Select(c => c.Nome).ToList(),
            categorie.Where(c => c.Tipo == TipoMovimento.Uscita).Select(c => c.Nome).ToList(),
            modalita,
            fornitori));
        return TypedResults.File(contenuto, ContentTypeXlsx, NomeFileModello);
    }

    private static async Task<Results<Ok<AnteprimaImportazioneDto>, ValidationProblem>> Anteprima(
        CasaDbContext db, IUtenteCorrente utenteCorrente, IFormFile? file, CancellationToken ct)
    {
        List<RigaLetta> lette;
        try
        {
            lette = await LeggiAsync(file, ct);
        }
        catch (FileNonValidoException ex)
        {
            return Problemi.NonValido("file", ex.Message);
        }

        var anagrafiche = await AnagraficheAttive.CaricaAsync(db, utenteCorrente.Id, ct);
        var righe = lette.Select(l => Costruisci(l, anagrafiche)).ToList();
        await SegnaDuplicatiAsync(db, righe, ct);

        var valide = righe.Where(r => r.Dati is not null).Select(r => r.Dati!).ToList();
        var totali = new TotaliImportazione(
            valide.Where(d => d.Tipo == TipoMovimento.Entrata).Sum(d => d.Importo),
            valide.Where(d => d.Tipo == TipoMovimento.Uscita).Sum(d => d.Importo));
        return TypedResults.Ok(new AnteprimaImportazioneDto(righe, totali, righe.Count(r => r.Stato == StatoRigaImportazione.Errore)));
    }

    private static async Task<List<RigaLetta>> LeggiAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            throw new FileNonValidoException("Selezionare un file .xlsx.");
        }
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new FileNonValidoException("Il file deve essere in formato .xlsx.");
        }
        if (file.Length > LettoreModello.DimensioneMassima)
        {
            throw new FileNonValidoException("Il file supera 1 MB.");
        }

        // Solo in memoria: il file non viene mai scritto su disco né conservato.
        using var memoria = new MemoryStream((int)file.Length);
        await file.CopyToAsync(memoria, ct);
        memoria.Position = 0;
        return LettoreModello.Leggi(memoria);
    }

    private static RigaAnteprimaDto Costruisci(RigaLetta lettura, AnagraficheAttive anagrafiche)
    {
        var (dati, errori) = ValidatoreRighe.Valida(lettura, anagrafiche);
        return new RigaAnteprimaDto(
            lettura.Riga,
            dati is null ? StatoRigaImportazione.Errore : StatoRigaImportazione.Valida,
            errori,
            lettura.Data,
            lettura.Tipo,
            lettura.Importo,
            lettura.Categoria,
            lettura.Modalita,
            lettura.Fornitore,
            lettura.Descrizione,
            dati);
    }

    /// <summary>
    /// Una riga valida è un possibile duplicato se esiste un movimento con stessa data, tipo, importo,
    /// modalità e categoria. Ogni movimento esistente "copre" una sola riga del file.
    /// </summary>
    private static async Task SegnaDuplicatiAsync(CasaDbContext db, List<RigaAnteprimaDto> righe, CancellationToken ct)
    {
        var valide = righe.Where(r => r.Stato == StatoRigaImportazione.Valida).ToList();
        if (valide.Count == 0)
        {
            return;
        }

        var dal = valide.Min(r => r.Dati!.Data);
        var al = valide.Max(r => r.Dati!.Data);
        var esistenti = await db.Movimenti.AsNoTracking()
            .Where(m => m.Data >= dal && m.Data <= al && m.CategoriaId != null)
            .Select(m => new { m.Data, m.Tipo, m.Importo, m.ModalitaPagamentoId, m.CategoriaId })
            .ToListAsync(ct);
        var disponibili = esistenti
            .GroupBy(m => (m.Data, m.Tipo, m.Importo, m.ModalitaPagamentoId, m.CategoriaId))
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var riga in valide)
        {
            var d = riga.Dati!;
            var chiave = (d.Data, d.Tipo, d.Importo, d.ModalitaPagamentoId, (int?)d.CategoriaId);
            if (disponibili.TryGetValue(chiave, out var rimasti) && rimasti > 0)
            {
                disponibili[chiave] = rimasti - 1;
                var indice = righe.IndexOf(riga);
                righe[indice] = riga with { Stato = StatoRigaImportazione.PossibileDuplicato };
            }
        }
    }

    /// <summary>Rivalida ogni riga e le registra in un'unica transazione: se una è errata, nessuna è salvata.</summary>
    private static async Task<Results<Ok<EsitoImportazioneDto>, ValidationProblem>> Conferma(
        CasaDbContext db, IUtenteCorrente utenteCorrente, ConfermaImportazioneRichiesta richiesta, CancellationToken ct)
    {
        var anagrafiche = await AnagraficheAttive.CaricaAsync(db, utenteCorrente.Id, ct);

        var errori = new Dictionary<string, string[]>();
        for (var i = 0; i < richiesta.Righe.Count; i++)
        {
            var motivi = ValidatoreRighe.Valida(richiesta.Righe[i], anagrafiche);
            if (motivi.Count > 0)
            {
                errori[$"riga {richiesta.Righe[i].Riga ?? i + 1}"] = [.. motivi];
            }
        }
        if (errori.Count > 0)
        {
            return TypedResults.ValidationProblem(errori);
        }

        foreach (var dati in richiesta.Righe)
        {
            db.Movimenti.Add(new Movimento
            {
                CreatoDaUtenteId = utenteCorrente.Id,
                Tipo = dati.Tipo,
                Data = dati.Data,
                Importo = dati.Importo,
                CategoriaId = dati.CategoriaId,
                ModalitaPagamentoId = dati.ModalitaPagamentoId,
                FornitoreId = dati.FornitoreId,
                Descrizione = string.IsNullOrWhiteSpace(dati.Descrizione) ? null : dati.Descrizione.Trim(),
            });
        }
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new EsitoImportazioneDto(richiesta.Righe.Count));
    }
}
