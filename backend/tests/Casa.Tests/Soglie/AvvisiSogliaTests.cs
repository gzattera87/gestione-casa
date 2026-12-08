using Casa.Api.Anagrafiche;
using Casa.Api.Soglie;
using Casa.Domain;
using Casa.Infrastructure.Contesto;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.Extensions.DependencyInjection;

namespace Casa.Tests.Soglie;

/// <summary>Soglie di una categoria impostate tramite l'API delle categorie.</summary>
public static class CasaSoglie
{
    public static async Task ImpostaSoglieAsync(this CasaDiProva casa, string categoria, params SogliaSpesaRichiesta[] soglie)
    {
        var c = casa.Categorie.Single(x => x.Nome == categoria);
        var risposta = await casa.Client.PutAsync($"{casa.Client.Categorie}/{c.Id}",
            new CategoriaRichiesta(c.Nome, c.Tipo, c.Icona, c.Colore, Soglie: [.. soglie]));
        risposta.EnsureSuccessStatusCode();
    }
}

/// <summary>Servizio <see cref="IAvvisiSoglia"/> chiamato direttamente, con dati creati tramite l'API.</summary>
public sealed class AvvisiSogliaTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    private static readonly DateOnly Febbraio15 = new(2027, 2, 15);
    private static readonly DateOnly Marzo5 = new(2027, 3, 5);
    private static readonly DateOnly Marzo20 = new(2027, 3, 20);
    private static readonly DateOnly Marzo28 = new(2027, 3, 28);
    private static readonly DateOnly Aprile2 = new(2027, 4, 2);
    private static readonly SogliaSpesaRichiesta Mensile300 = new(PeriodoSoglia.Mensile, 300m, 80);

    private async Task<List<AvvisoSogliaDto>> CalcolaAsync(CasaDiProva casa, DateOnly data,
        string? categoria = "Spesa alimentare", TipoMovimento tipo = TipoMovimento.Uscita)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<AbitazioneCorrente>()
            .Imposta(casa.Client.AbitazioneId, RuoloAbitazione.Amministratore);
        var categoriaId = categoria is null ? (int?)null : casa.Categoria(categoria);
        return await scope.ServiceProvider.GetRequiredService<IAvvisiSoglia>()
            .CalcolaAsync(categoriaId, tipo, data, CancellationToken.None);
    }

    /// <summary>Marzo 2027: 200 € di spesa alimentare, più 100 € a febbraio che non contano per il mese.</summary>
    private async Task<CasaDiProva> CasaConSpeseAsync(params SogliaSpesaRichiesta[] soglie)
    {
        var casa = await NuovaCasaAsync();
        await casa.ImpostaSoglieAsync("Spesa alimentare", soglie);
        await casa.UscitaAsync(100m, Febbraio15);
        await casa.UscitaAsync(120m, Marzo5);
        await casa.UscitaAsync(80m, Marzo5);
        return casa;
    }

    [Fact]
    public async Task Soglia_mensile_somma_le_uscite_del_mese_della_data()
    {
        var casa = await CasaConSpeseAsync(Mensile300);
        await casa.UscitaAsync(50m, Marzo20);

        var avviso = Assert.Single(await CalcolaAsync(casa, Marzo20));

        Assert.Equal(250m, avviso.Speso);
        Assert.Equal(83, avviso.PercentualeRaggiunta);
        Assert.False(avviso.Superata);
        Assert.Equal(PeriodoSoglia.Mensile, avviso.Periodo);
        Assert.Equal((new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31)), (avviso.InizioPeriodo, avviso.FinePeriodo));
        Assert.Equal((300m, (short)80), (avviso.ImportoSoglia, avviso.PercentualeAvviso));
        Assert.Equal("Spesa alimentare", avviso.CategoriaNome);
        Assert.Equal(casa.Categoria("Spesa alimentare"), avviso.CategoriaId);
    }

    [Fact]
    public async Task Movimento_retrodatato_conta_nel_mese_della_sua_data()
    {
        var casa = await CasaConSpeseAsync(Mensile300);
        await casa.UscitaAsync(500m, Aprile2);
        await casa.UscitaAsync(50m, Marzo28);

        var avviso = Assert.Single(await CalcolaAsync(casa, Marzo28));

        Assert.Equal(250m, avviso.Speso);
        Assert.Equal(new DateOnly(2027, 3, 1), avviso.InizioPeriodo);
    }

    [Fact]
    public async Task Sotto_il_livello_di_avviso_nessun_avviso()
    {
        var casa = await CasaConSpeseAsync(Mensile300);

        Assert.Empty(await CalcolaAsync(casa, Marzo5));
    }

    [Fact]
    public async Task Livello_esattamente_raggiunto_avvisa()
    {
        var casa = await CasaConSpeseAsync(Mensile300);
        await casa.UscitaAsync(40m, Marzo20);

        var avviso = Assert.Single(await CalcolaAsync(casa, Marzo20));

        Assert.Equal(240m, avviso.Speso);
        Assert.Equal(80, avviso.PercentualeRaggiunta);
    }

    [Fact]
    public async Task Soglia_superata_e_marcata()
    {
        var casa = await CasaConSpeseAsync(Mensile300);
        await casa.UscitaAsync(90m, Marzo20);
        await casa.UscitaAsync(30m, Marzo20);

        var avviso = Assert.Single(await CalcolaAsync(casa, Marzo20));

        Assert.Equal(320m, avviso.Speso);
        Assert.True(avviso.Superata);
        Assert.Equal(106, avviso.PercentualeRaggiunta); // 106,67% per difetto
    }

    [Fact]
    public async Task Piu_soglie_raggiunte_un_avviso_per_soglia()
    {
        var annuale = new SogliaSpesaRichiesta(PeriodoSoglia.Annuale, 500m, 50);
        var nonRaggiunta = new SogliaSpesaRichiesta(PeriodoSoglia.Mensile, 1000m, 90);
        var casa = await CasaConSpeseAsync(Mensile300, annuale, nonRaggiunta);
        await casa.UscitaAsync(50m, Marzo20);

        var avvisi = await CalcolaAsync(casa, Marzo20);

        Assert.Equal(2, avvisi.Count);
        Assert.Equal(250m, avvisi.Single(a => a.Periodo == PeriodoSoglia.Mensile).Speso);
        var anno = avvisi.Single(a => a.Periodo == PeriodoSoglia.Annuale);
        Assert.Equal(350m, anno.Speso);
        Assert.Equal((new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)), (anno.InizioPeriodo, anno.FinePeriodo));
    }

    [Fact]
    public async Task Entrate_giroconti_e_altre_categorie_non_contano()
    {
        var casa = await CasaConSpeseAsync(Mensile300);
        await casa.UscitaAsync(500m, Marzo20, categoria: "Svago");
        await casa.GirocontoAsync(500m, Marzo20, casa.Conto, casa.Contanti);

        Assert.Empty(await CalcolaAsync(casa, Marzo20));
        Assert.Empty(await CalcolaAsync(casa, Marzo20, tipo: TipoMovimento.Entrata));
        Assert.Empty(await CalcolaAsync(casa, Marzo20, categoria: null, tipo: TipoMovimento.Giroconto));
    }

    [Fact]
    public async Task Categoria_senza_soglie_nessun_avviso()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(5000m, Marzo20);

        Assert.Empty(await CalcolaAsync(casa, Marzo20));
    }

    // Isolamento: le uscite di un'altra abitazione in una categoria omonima non contano.
    [Fact]
    public async Task Spesa_di_un_altra_abitazione_non_contribuisce()
    {
        var milano = await NuovaCasaAsync("Anna");
        var mare = await NuovaCasaAsync("Mario");
        await milano.ImpostaSoglieAsync("Spesa alimentare", Mensile300);
        await mare.ImpostaSoglieAsync("Spesa alimentare", Mensile300);
        await mare.UscitaAsync(500m, Marzo5);
        await milano.UscitaAsync(50m, Marzo20);

        Assert.Empty(await CalcolaAsync(milano, Marzo20));
        Assert.Equal(500m, Assert.Single(await CalcolaAsync(mare, Marzo20)).Speso);
    }
}
