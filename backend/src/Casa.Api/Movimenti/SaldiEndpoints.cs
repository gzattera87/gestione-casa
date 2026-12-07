using Casa.Api.Abitazioni;
using Casa.Domain;
using Casa.Infrastructure;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Casa.Api.Movimenti;

public sealed record SaldoModalitaDto(int Id, string Nome, TipoModalita Tipo, decimal Saldo);

public sealed record SaldiDto(List<SaldoModalitaDto> Modalita, decimal Totale);

/// <summary>GET /modalita-pagamento/saldi: saldo corrente di ogni modalità attiva, calcolato e mai memorizzato.</summary>
public sealed class SaldiEndpoints : IModuloAbitazione
{
    public void Map(RouteGroupBuilder abitazione) =>
        abitazione.MapGet("/modalita-pagamento/saldi", Saldi)
            .WithTags("Modalità di pagamento")
            .WithName("GetSaldiModalitaPagamento");

    /// <summary>
    /// Saldo = saldo iniziale + entrate − uscite + giroconti in ingresso − giroconti in uscita,
    /// contando solo i movimenti dalla data del saldo iniziale in poi. Un'unica query aggregata.
    /// </summary>
    private static async Task<Ok<SaldiDto>> Saldi(CasaDbContext db, CancellationToken ct)
    {
        var saldi = await db.ModalitaPagamento.AsNoTracking()
            .Where(m => m.Attiva)
            .OrderBy(m => m.Ordine)
            .ThenBy(m => m.Nome)
            .Select(m => new SaldoModalitaDto(
                m.Id,
                m.Nome,
                m.Tipo,
                m.SaldoIniziale + db.Movimenti
                    .Where(mv => (mv.ModalitaPagamentoId == m.Id || mv.ModalitaDestinazioneId == m.Id)
                        && (m.DataSaldoIniziale == null || mv.Data >= m.DataSaldoIniziale))
                    .Sum(mv => mv.Tipo == TipoMovimento.Entrata ? mv.Importo
                        : mv.Tipo == TipoMovimento.Uscita ? -mv.Importo
                        : mv.ModalitaDestinazioneId == m.Id ? mv.Importo
                        : -mv.Importo)))
            .ToListAsync(ct);

        return TypedResults.Ok(new SaldiDto(saldi, saldi.Sum(s => s.Saldo)));
    }
}
