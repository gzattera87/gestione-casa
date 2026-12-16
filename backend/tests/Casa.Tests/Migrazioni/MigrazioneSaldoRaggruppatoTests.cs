using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Casa.Tests.Migrazioni;

// dare-avere: dopo AddSaldoRaggruppato un movimento può saldare più voci; i saldi esistenti restano.
[Collection(DatabaseCollection.Nome)]
public sealed class MigrazioneSaldoRaggruppatoTests(DatabaseFixture database) : IAsyncLifetime
{
    private const string Precedente = "20261211113627_AddDareAvere";
    private const string AddSaldoRaggruppato = "20261216065303_AddSaldoRaggruppato";

    private readonly string _connectionString = database.ConnectionStringPer("migrazione_saldo_raggruppato");
    private readonly AbitazioneCorrente _corrente = new();
    private int _movimentoId;
    private int _utenteId;

    private CasaDbContext NuovoContext() =>
        new(new DbContextOptionsBuilder<CasaDbContext>().UseNpgsql(_connectionString).Options,
            _corrente, TimeProvider.System);

    private VoceDareAvere Voce(int? movimentoId) => new()
    {
        Tipo = TipoVoceDareAvere.Debito,
        Controparte = "Paolo",
        Importo = 50m,
        Data = new DateOnly(2027, 2, 1),
        CreatoDaUtenteId = _utenteId,
        MovimentoId = movimentoId,
    };

    /// <summary>
    /// Database alla migrazione precedente, con una voce già saldata. Le tabelle coinvolte hanno le stesse
    /// colonne del modello attuale (cambiano solo gli indici), quindi i dati si inseriscono con EF.
    /// </summary>
    public async Task InitializeAsync()
    {
        await using var db = NuovoContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Precedente);

        var abitazione = new Abitazione { Nome = "Casa Milano" };
        var utente = new Utente { FirebaseUid = "uid-mario", Email = "mario@example.com" };
        db.AddRange(abitazione, utente);
        await db.SaveChangesAsync();
        _utenteId = utente.Id;
        _corrente.Imposta(abitazione.Id, RuoloAbitazione.Amministratore);

        var categoria = new Categoria { Nome = "Prestiti", Tipo = TipoMovimento.Uscita };
        var modalita = new ModalitaPagamento { Nome = "Contanti", Tipo = TipoModalita.Contanti };
        db.AddRange(categoria, modalita);
        await db.SaveChangesAsync();

        var movimento = new Movimento
        {
            Tipo = TipoMovimento.Uscita,
            Data = new DateOnly(2027, 2, 10),
            Importo = 50m,
            CategoriaId = categoria.Id,
            ModalitaPagamentoId = modalita.Id,
            CreatoDaUtenteId = utente.Id,
        };
        db.Movimenti.Add(movimento);
        await db.SaveChangesAsync();
        _movimentoId = movimento.Id;

        db.VociDareAvere.Add(Voce(_movimentoId));
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Due_voci_possono_avere_lo_stesso_movimento_e_i_saldi_esistenti_restano()
    {
        await using var db = NuovoContext();

        await db.GetService<IMigrator>().MigrateAsync(AddSaldoRaggruppato);
        db.VociDareAvere.Add(Voce(_movimentoId));
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.VociDareAvere.CountAsync(v => v.MovimentoId == _movimentoId));
    }

    [Fact]
    public async Task Senza_gruppi_si_torna_alla_migrazione_precedente()
    {
        await using var db = NuovoContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(AddSaldoRaggruppato);

        await migrator.MigrateAsync(Precedente);

        Assert.Equal(1, await db.VociDareAvere.CountAsync(v => v.MovimentoId == _movimentoId));
        db.VociDareAvere.Add(Voce(_movimentoId));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
