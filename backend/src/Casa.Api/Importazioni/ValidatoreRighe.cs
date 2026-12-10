using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Movimenti;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Importazioni;

/// <summary>Anagrafiche attive dell'abitazione corrente (il filtro globale esclude le altre), caricate una volta per richiesta.</summary>
public sealed class AnagraficheAttive
{
    private readonly Dictionary<int, (string Nome, TipoMovimento Tipo)> _categorie;
    private readonly Dictionary<int, string> _modalita;
    private readonly Dictionary<int, string> _fornitori;
    private readonly HashSet<int> _modalitaPerEntrate;
    private readonly Dictionary<string, int> _categoriePerNome;
    private readonly Dictionary<string, int> _modalitaPerNome;
    private readonly Dictionary<string, int> _fornitoriPerNome;

    private AnagraficheAttive(
        Dictionary<int, (string, TipoMovimento)> categorie,
        Dictionary<int, string> modalita,
        Dictionary<int, string> fornitori,
        HashSet<int> modalitaPerEntrate)
    {
        _modalitaPerEntrate = modalitaPerEntrate;
        _categorie = categorie;
        _modalita = modalita;
        _fornitori = fornitori;
        _categoriePerNome = PerNome(categorie.ToDictionary(c => c.Key, c => c.Value.Item1));
        _modalitaPerNome = PerNome(modalita);
        _fornitoriPerNome = PerNome(fornitori);
    }

    public static async Task<AnagraficheAttive> CaricaAsync(CasaDbContext db, int utenteId, CancellationToken ct)
    {
        var categorie = await db.Categorie.AsNoTracking().Where(c => c.Attiva)
            .Select(c => new { c.Id, c.Nome, c.Tipo }).ToListAsync(ct);
        var modalita = await db.ModalitaPagamento.AsNoTracking().Where(m => m.Attiva)
            .Select(m => new { m.Id, m.Nome }).ToListAsync(ct);
        var fornitori = await db.Fornitori.AsNoTracking().Where(f => f.Attiva)
            .Select(f => new { f.Id, f.Nome }).ToListAsync(ct);
        var perEntrate = await db.ModalitaPagamento.AsNoTracking().Where(m => m.Attiva)
            .Where(VisibilitaEntrate.ModalitaPerEntrate(utenteId))
            .Select(m => m.Id).ToListAsync(ct);
        return new AnagraficheAttive(
            categorie.ToDictionary(c => c.Id, c => (c.Nome, c.Tipo)),
            modalita.ToDictionary(m => m.Id, m => m.Nome),
            fornitori.ToDictionary(f => f.Id, f => f.Nome),
            [.. perEntrate]);
    }

    private static Dictionary<string, int> PerNome(Dictionary<int, string> voci)
    {
        var perNome = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, nome) in voci)
        {
            perNome.TryAdd(nome.Trim(), id);
        }
        return perNome;
    }

    public int? CategoriaPerNome(string? nome) => Trova(_categoriePerNome, nome);
    public int? ModalitaPerNome(string? nome) => Trova(_modalitaPerNome, nome);
    public int? FornitorePerNome(string? nome) => Trova(_fornitoriPerNome, nome);

    private static int? Trova(Dictionary<string, int> perNome, string? nome) =>
        nome is not null && perNome.TryGetValue(nome.Trim(), out var id) ? id : null;

    public bool EsisteCategoria(int id, out TipoMovimento tipo, out string nome)
    {
        var trovata = _categorie.TryGetValue(id, out var voce);
        (nome, tipo) = voce;
        nome ??= "";
        return trovata;
    }

    public string? NomeCategoria(int? id) => id is { } i && _categorie.TryGetValue(i, out var v) ? v.Nome : null;
    public string? NomeModalita(int? id) => id is { } i && _modalita.TryGetValue(i, out var n) ? n : null;
    public string? NomeFornitore(int? id) => id is { } i && _fornitori.TryGetValue(i, out var n) ? n : null;
    public bool EsisteModalita(int id) => _modalita.ContainsKey(id);
    public bool EsisteFornitore(int id) => _fornitori.ContainsKey(id);

    /// <summary>Motivo di scarto di un'entrata su una modalità attiva di un altro membro, null se va bene.</summary>
    public string? ErroreModalitaPerEntrate(TipoMovimento? tipo, int? modalitaId) =>
        tipo == TipoMovimento.Entrata && modalitaId is { } id && _modalita.TryGetValue(id, out var nome)
            && !_modalitaPerEntrate.Contains(id)
            ? $"La modalità «{nome}» è di un altro membro: non puoi registrarvi entrate."
            : null;
}

/// <summary>Dati di una riga nella forma attesa da <see cref="DatiMovimentoValidator"/>.</summary>
internal sealed record DatiRiga(
    TipoMovimento Tipo, decimal Importo, int? CategoriaId, int ModalitaPagamentoId, int? FornitoreId, string? Descrizione) : IDatiMovimento
{
    public int? ModalitaDestinazioneId => null;
}

/// <summary>
/// Regole di validità di una riga importata, le stesse del modulo movimento: forma (importo, descrizione)
/// con <see cref="DatiMovimentoValidator"/> e riferimenti ad anagrafiche attive dell'abitazione.
/// Restituisce un solo motivo per campo.
/// </summary>
public static class ValidatoreRighe
{
    private static readonly DatiMovimentoValidator Forma = new();

    private static readonly string[] CampiDiForma = ["importo", "descrizione"];

    /// <summary>Riga letta dal file: i nomi di anagrafica sono risolti con <paramref name="anagrafiche"/>.</summary>
    public static (DatiImportazione? Dati, List<string> Errori) Valida(RigaLetta riga, AnagraficheAttive anagrafiche)
    {
        var errori = new List<string>(riga.Errori);
        var categoriaId = anagrafiche.CategoriaPerNome(riga.Categoria);
        var modalitaId = anagrafiche.ModalitaPerNome(riga.Modalita);
        var fornitoreId = anagrafiche.FornitorePerNome(riga.Fornitore);

        if (riga.Categoria is null)
        {
            errori.Add("La categoria è obbligatoria.");
        }
        else if (categoriaId is null)
        {
            errori.Add($"La categoria «{riga.Categoria}» non esiste o è disattivata.");
        }
        else if (riga.Tipo is { } tipo && anagrafiche.EsisteCategoria(categoriaId.Value, out var tipoCategoria, out _) && tipoCategoria != tipo)
        {
            errori.Add($"La categoria «{riga.Categoria}» è di tipo {tipoCategoria}, il movimento di tipo {tipo}.");
        }

        if (riga.Modalita is null)
        {
            errori.Add("La modalità di pagamento è obbligatoria.");
        }
        else if (modalitaId is null)
        {
            errori.Add($"La modalità di pagamento «{riga.Modalita}» non esiste o è disattivata.");
        }
        else if (anagrafiche.ErroreModalitaPerEntrate(riga.Tipo, modalitaId) is { } erroreEntrata)
        {
            errori.Add(erroreEntrata);
        }

        if (riga.Fornitore is not null && fornitoreId is null)
        {
            errori.Add($"Il fornitore «{riga.Fornitore}» non esiste o è disattivato.");
        }

        if (riga.Tipo is { } t && riga.Importo is { } importo)
        {
            errori.AddRange(ErroriDiForma(new DatiRiga(t, importo, categoriaId, modalitaId ?? 0, fornitoreId, riga.Descrizione?.Trim())));
        }

        if (errori.Count > 0 || riga.Data is not { } data || riga.Tipo is not { } tipoRiga || riga.Importo is not { } importoRiga)
        {
            return (null, errori);
        }

        return (new DatiImportazione(
            data, tipoRiga, importoRiga, categoriaId!.Value, modalitaId!.Value, fornitoreId, riga.Descrizione, riga.Riga), errori);
    }

    /// <summary>Riga già risolta (conferma): rivalida forma e riferimenti senza fidarsi del client.</summary>
    public static List<string> Valida(DatiImportazione dati, AnagraficheAttive anagrafiche)
    {
        var errori = new List<string>();
        if (dati.Tipo is not (TipoMovimento.Entrata or TipoMovimento.Uscita))
        {
            errori.Add("Il tipo deve essere Entrata o Uscita.");
        }
        if (dati.Data == default)
        {
            errori.Add("La data è obbligatoria.");
        }

        if (!anagrafiche.EsisteCategoria(dati.CategoriaId, out var tipoCategoria, out _))
        {
            errori.Add("La categoria non esiste o è disattivata.");
        }
        else if (tipoCategoria != dati.Tipo)
        {
            errori.Add($"La categoria è di tipo {tipoCategoria}, il movimento di tipo {dati.Tipo}.");
        }
        if (!anagrafiche.EsisteModalita(dati.ModalitaPagamentoId))
        {
            errori.Add("La modalità di pagamento non esiste o è disattivata.");
        }
        else if (anagrafiche.ErroreModalitaPerEntrate(dati.Tipo, dati.ModalitaPagamentoId) is { } erroreEntrata)
        {
            errori.Add(erroreEntrata);
        }
        if (dati.FornitoreId is { } fornitoreId && !anagrafiche.EsisteFornitore(fornitoreId))
        {
            errori.Add("Il fornitore non esiste o è disattivato.");
        }

        errori.AddRange(ErroriDiForma(new DatiRiga(
            dati.Tipo, dati.Importo, dati.CategoriaId, dati.ModalitaPagamentoId, dati.FornitoreId, dati.Descrizione?.Trim())));
        return errori;
    }

    private static IEnumerable<string> ErroriDiForma(DatiRiga dati) =>
        Forma.Validate(dati).Errors
            .Where(e => CampiDiForma.Contains(e.PropertyName, StringComparer.OrdinalIgnoreCase))
            .GroupBy(e => e.PropertyName.ToLowerInvariant())
            .Select(g => g.First().ErrorMessage);
}
