using Casa.Domain;

namespace Casa.Tests.ListeSpesa;

// lista-spesa — Articolo acquistato: autore e data impostati, azzerati e non sovrascritti.
public sealed class ArticoloSpesaTests
{
    private static readonly DateTimeOffset Prima = new(2027, 3, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Dopo = Prima.AddHours(1);

    private static ArticoloSpesa Latte() => new() { Nome = "Latte" };

    [Fact]
    public void Un_articolo_nuovo_e_da_acquistare()
    {
        var articolo = Latte();

        Assert.False(articolo.Acquistato);
        Assert.Null(articolo.AcquistatoIl);
        Assert.Null(articolo.AcquistatoDaUtenteId);
    }

    [Fact]
    public void La_spunta_registra_autore_e_data()
    {
        var articolo = Latte();

        articolo.SegnaAcquistato(7, Prima);

        Assert.True(articolo.Acquistato);
        Assert.Equal(Prima, articolo.AcquistatoIl);
        Assert.Equal(7, articolo.AcquistatoDaUtenteId);
    }

    [Fact]
    public void Ripetere_la_spunta_non_cambia_autore_e_data()
    {
        var articolo = Latte();
        articolo.SegnaAcquistato(7, Prima);

        articolo.SegnaAcquistato(8, Dopo);

        Assert.Equal(Prima, articolo.AcquistatoIl);
        Assert.Equal(7, articolo.AcquistatoDaUtenteId);
    }

    [Fact]
    public void Annullare_la_spunta_azzera_autore_e_data()
    {
        var articolo = Latte();
        articolo.SegnaAcquistato(7, Prima);

        articolo.SegnaDaAcquistare();
        articolo.SegnaDaAcquistare();

        Assert.False(articolo.Acquistato);
        Assert.Null(articolo.AcquistatoIl);
        Assert.Null(articolo.AcquistatoDaUtenteId);
    }
}
