using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests;

// 5.4 — Query filter: entità di un'altra abitazione non visibile
[Collection(DatabaseCollection.Nome)]
public sealed class FiltroAbitazioneTests(DatabaseFixture database) : IAsyncLifetime
{
    /// <summary>Entità di dominio fittizia: in questa change non ne esistono ancora di reali.</summary>
    public sealed class Nota : Entita, IDiAbitazione
    {
        public int AbitazioneId { get; set; }
        public required string Testo { get; set; }
    }

    private sealed class ContextDiProva(DbContextOptions options, AbitazioneCorrente corrente)
        : CasaDbContext(options, corrente, TimeProvider.System)
    {
        public DbSet<Nota> Note => Set<Nota>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Nota>().HasOne<Abitazione>().WithMany().HasForeignKey(n => n.AbitazioneId);
            base.OnModelCreating(modelBuilder);
        }
    }

    private readonly string _connectionString = database.ConnectionStringPer("filtro_abitazione");
    private int _casaMilano;
    private int _casaAlMare;

    private ContextDiProva NuovoContext(int? abitazioneCorrente)
    {
        var corrente = new AbitazioneCorrente();
        if (abitazioneCorrente is { } id)
        {
            corrente.Imposta(id, RuoloAbitazione.Amministratore);
        }
        var options = new DbContextOptionsBuilder<ContextDiProva>().UseNpgsql(_connectionString).Options;
        return new ContextDiProva(options, corrente);
    }

    public async Task InitializeAsync()
    {
        await using var db = NuovoContext(null);
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();

        var milano = new Abitazione { Nome = "Casa Milano" };
        var mare = new Abitazione { Nome = "Casa al mare" };
        db.Abitazioni.AddRange(milano, mare);
        await db.SaveChangesAsync();
        (_casaMilano, _casaAlMare) = (milano.Id, mare.Id);

        await using (var dbMilano = NuovoContext(_casaMilano))
        {
            dbMilano.Note.Add(new Nota { Testo = "spesa Milano" });
            await dbMilano.SaveChangesAsync();
        }
        await using (var dbMare = NuovoContext(_casaAlMare))
        {
            dbMare.Note.Add(new Nota { Testo = "spesa mare" });
            await dbMare.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Si_vedono_solo_le_entita_dell_abitazione_corrente()
    {
        await using var db = NuovoContext(_casaAlMare);

        var note = await db.Note.ToListAsync();

        var nota = Assert.Single(note);
        Assert.Equal("spesa mare", nota.Testo);
        Assert.Equal(_casaAlMare, nota.AbitazioneId);
    }

    [Fact]
    public async Task Entita_di_un_altra_abitazione_non_si_trova_per_Id()
    {
        int idNotaMilano;
        await using (var dbMilano = NuovoContext(_casaMilano))
        {
            idNotaMilano = await dbMilano.Note.Select(n => n.Id).SingleAsync();
        }

        await using var dbMare = NuovoContext(_casaAlMare);
        Assert.Null(await dbMare.Note.SingleOrDefaultAsync(n => n.Id == idNotaMilano));
    }

    [Fact]
    public async Task Senza_abitazione_corrente_non_si_vede_nulla()
    {
        await using var db = NuovoContext(null);

        Assert.Empty(await db.Note.ToListAsync());
    }

    [Fact]
    public async Task Salvare_con_AbitazioneId_diverso_da_quella_corrente_e_rifiutato()
    {
        await using var db = NuovoContext(_casaMilano);
        db.Note.Add(new Nota { Testo = "intrusa", AbitazioneId = _casaAlMare });

        await Assert.ThrowsAsync<AbitazioneNonValidaException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Spostare_un_entita_in_un_altra_abitazione_e_rifiutato()
    {
        await using var db = NuovoContext(_casaMilano);
        var nota = await db.Note.SingleAsync();
        nota.AbitazioneId = _casaAlMare;

        await Assert.ThrowsAsync<AbitazioneNonValidaException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Le_colonne_di_audit_sono_valorizzate()
    {
        await using var db = NuovoContext(_casaMilano);
        var nota = await db.Note.SingleAsync();

        Assert.NotEqual(default, nota.CreatoIl);
        Assert.Equal(nota.CreatoIl, nota.ModificatoIl);
    }
}
