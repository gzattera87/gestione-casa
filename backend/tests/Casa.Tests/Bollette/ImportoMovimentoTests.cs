using Casa.Domain;

namespace Casa.Tests.Bollette;

// bollette — Importo del movimento di pagamento (funzione pura, senza database)
public sealed class ImportoMovimentoTests
{
    [Theory]
    [InlineData(300, 120, 180)]
    [InlineData(300, null, 300)]
    [InlineData(80, -30, 80)]
    [InlineData(-20, null, 20)]
    [InlineData(-20, -5, 20)]
    [InlineData(-20, 5, 20)]
    // Dati storici con quota non più valida: importo pieno.
    [InlineData(100, 100, 100)]
    [InlineData(100, 120, 100)]
    public void Sottrae_solo_una_quota_positiva_minore_dell_importo(int importo, int? quota, int atteso)
    {
        var bolletta = new Bolletta { Importo = importo };
        bolletta.ImpostaConguaglio(true, quota);

        Assert.Equal(atteso, bolletta.ImportoMovimento);
    }
}
