using Casa.Domain;
using Casa.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Soglie;

/// <summary>
/// Soglia di spesa raggiunta: la spesa del periodo (<see cref="InizioPeriodo"/>–<see cref="FinePeriodo"/>)
/// è almeno <see cref="PercentualeAvviso"/>% di <see cref="ImportoSoglia"/>.
/// </summary>
public sealed record AvvisoSogliaDto(
    int SogliaId,
    int CategoriaId,
    string CategoriaNome,
    PeriodoSoglia Periodo,
    DateOnly InizioPeriodo,
    DateOnly FinePeriodo,
    decimal ImportoSoglia,
    short PercentualeAvviso,
    decimal Speso,
    // Speso / importo in percentuale, arrotondata per difetto (250 su 300 → 83).
    int PercentualeRaggiunta,
    // Speso oltre l'importo della soglia.
    bool Superata);

/// <summary>Calcola, dopo il salvataggio di un movimento, le soglie della sua categoria raggiunte nel periodo.</summary>
public interface IAvvisiSoglia
{
    /// <summary>
    /// Soglie della categoria per cui le uscite del mese o dell'anno solare che contiene <paramref name="data"/>
    /// hanno raggiunto il livello di avviso. Vuoto per entrate, giroconti e movimenti senza categoria.
    /// </summary>
    Task<List<AvvisoSogliaDto>> CalcolaAsync(int? categoriaId, TipoMovimento tipo, DateOnly data, CancellationToken ct);
}

/// <summary>Senza stato: avvisa a ogni salvataggio che lascia la spesa al livello di avviso o oltre.</summary>
public sealed class AvvisiSoglia(CasaDbContext db) : IAvvisiSoglia
{
    public async Task<List<AvvisoSogliaDto>> CalcolaAsync(
        int? categoriaId, TipoMovimento tipo, DateOnly data, CancellationToken ct)
    {
        if (tipo != TipoMovimento.Uscita || categoriaId is null)
        {
            return [];
        }

        // Il filtro globale limita soglie e movimenti all'abitazione corrente.
        var soglie = await db.SoglieSpesa.AsNoTracking()
            .Where(s => s.CategoriaId == categoriaId)
            .OrderBy(s => s.Id)
            .Select(s => new { s.Id, s.Periodo, s.Importo, s.PercentualeAvviso, CategoriaNome = s.Categoria!.Nome })
            .ToListAsync(ct);

        var avvisi = new List<AvvisoSogliaDto>();
        foreach (var periodo in soglie.Select(s => s.Periodo).Distinct())
        {
            var (inizio, fine) = Intervallo(periodo, data);
            var speso = await db.Movimenti.AsNoTracking()
                .Where(m => m.Tipo == TipoMovimento.Uscita
                    && m.CategoriaId == categoriaId
                    && m.Data >= inizio
                    && m.Data <= fine)
                .SumAsync(m => m.Importo, ct);

            avvisi.AddRange(soglie
                .Where(s => s.Periodo == periodo && speso * 100 >= s.Importo * s.PercentualeAvviso)
                .Select(s => new AvvisoSogliaDto(
                    s.Id,
                    categoriaId.Value,
                    s.CategoriaNome,
                    periodo,
                    inizio,
                    fine,
                    s.Importo,
                    s.PercentualeAvviso,
                    speso,
                    (int)decimal.Floor(speso * 100 / s.Importo),
                    speso > s.Importo)));
        }

        return [.. avvisi.OrderBy(a => a.SogliaId)];
    }

    /// <summary>Mese o anno solare che contiene la data, estremi inclusi.</summary>
    public static (DateOnly Inizio, DateOnly Fine) Intervallo(PeriodoSoglia periodo, DateOnly data) => periodo switch
    {
        PeriodoSoglia.Mensile => (new DateOnly(data.Year, data.Month, 1),
            new DateOnly(data.Year, data.Month, DateTime.DaysInMonth(data.Year, data.Month))),
        _ => (new DateOnly(data.Year, 1, 1), new DateOnly(data.Year, 12, 31)),
    };
}
