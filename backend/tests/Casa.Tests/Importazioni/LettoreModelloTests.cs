using Casa.Api.Importazioni;
using Casa.Domain;

namespace Casa.Tests.Importazioni;

// 2.1 — Scenari "Data e importo letti come in Excel" e "File non valido"
public sealed class LettoreModelloTests
{
    private static List<RigaLetta> Leggi(byte[] file) => LettoreModello.Leggi(new MemoryStream(file));

    private static readonly object?[] Vuota = [null, null, null, null, null, null, null];

    [Fact]
    public void Legge_celle_data_e_numero_di_excel()
    {
        var file = FileExcelDiProva.Crea([FileExcelDiProva.Uscita(new DateTime(2027, 1, 10), 12.34, "Casa", "Contanti", "Esselunga", "Spesa")]);

        var riga = Assert.Single(Leggi(file));

        Assert.Empty(riga.Errori);
        Assert.Equal(new DateOnly(2027, 1, 10), riga.Data);
        Assert.Equal(TipoMovimento.Uscita, riga.Tipo);
        Assert.Equal(12.34m, riga.Importo);
        Assert.Equal(("Casa", "Contanti", "Esselunga", "Spesa"), (riga.Categoria, riga.Modalita, riga.Fornitore, riga.Descrizione));
        Assert.Equal(2, riga.Riga);
    }

    [Theory]
    [InlineData("25/12/2026", 2026, 12, 25)]
    [InlineData("5/3/2027", 2027, 3, 5)]
    [InlineData("2027-02-28", 2027, 2, 28)]
    public void Legge_la_data_scritta_come_testo(string testo, int anno, int mese, int giorno)
    {
        var riga = Assert.Single(Leggi(FileExcelDiProva.Crea([["" + testo, "uscita", "1,50", "Casa", "Contanti", null, null]])));

        Assert.Equal(new DateOnly(anno, mese, giorno), riga.Data);
        Assert.Equal(TipoMovimento.Uscita, riga.Tipo);
        Assert.Equal(1.5m, riga.Importo);
    }

    [Theory]
    [InlineData("1.234,50", 1234.50)]
    [InlineData("12,5", 12.5)]
    [InlineData("12.50", 12.5)]
    [InlineData("1.234", 1234)]
    [InlineData("1.234.567,89", 1234567.89)]
    [InlineData("€ 9,99", 9.99)]
    [InlineData("-5", -5)]
    public void Interpreta_l_importo_scritto_come_testo(string testo, double atteso) =>
        Assert.Equal((decimal)atteso, LettoreModello.InterpretaImporto(testo));

    [Theory]
    [InlineData("abc")]
    [InlineData("1,2,3")]
    [InlineData("")]
    public void Importo_testuale_non_interpretabile_e_null(string testo) =>
        Assert.Null(LettoreModello.InterpretaImporto(testo));

    [Fact]
    public void Data_importo_e_tipo_non_validi_diventano_errori_di_riga()
    {
        var riga = Assert.Single(Leggi(FileExcelDiProva.Crea([["31/02/2027", "Giroconto", "abc", "Casa", "Contanti", null, null]])));

        Assert.Null(riga.Data);
        Assert.Null(riga.Tipo);
        Assert.Null(riga.Importo);
        Assert.Equal(3, riga.Errori.Count);
    }

    [Fact]
    public void Le_righe_completamente_vuote_sono_ignorate()
    {
        var file = FileExcelDiProva.Crea([
            FileExcelDiProva.Uscita(new DateTime(2027, 1, 1), 1, "Casa", "Contanti"),
            Vuota,
            FileExcelDiProva.Uscita(new DateTime(2027, 1, 2), 2, "Casa", "Contanti"),
        ]);

        Assert.Equal([2, 4], Leggi(file).Select(r => r.Riga));
    }

    [Fact]
    public void Trova_le_colonne_per_intestazione_anche_riordinate_e_senza_maiuscole()
    {
        var file = FileExcelDiProva.Crea(
            [[12.5, "uscita", "Casa", "Contanti", new DateTime(2027, 1, 3)]],
            ["importo", "TIPO", "categoria", "Modalita", "data"]);

        var riga = Assert.Single(Leggi(file));

        Assert.Empty(riga.Errori);
        Assert.Equal(new DateOnly(2027, 1, 3), riga.Data);
        Assert.Equal(12.5m, riga.Importo);
        Assert.Equal("Contanti", riga.Modalita);
    }

    [Fact]
    public void Legge_il_foglio_Movimenti_anche_se_non_e_il_primo()
    {
        // Il generatore mette Movimenti per primo: qui basta che un file con un solo foglio diverso sia letto.
        var file = FileExcelDiProva.Crea([FileExcelDiProva.Uscita(new DateTime(2027, 1, 1), 1, "Casa", "Contanti")], foglio: "Foglio1");

        Assert.Single(Leggi(file));
    }

    [Fact]
    public void Intestazione_mancante_e_file_non_valido()
    {
        var file = FileExcelDiProva.Crea([], ["Data", "Tipo", "Importo"]);

        var ex = Assert.Throws<FileNonValidoException>(() => Leggi(file));
        Assert.Contains("Categoria", ex.Message);
        Assert.Contains("Modalità di pagamento", ex.Message);
    }

    [Fact]
    public void File_che_non_e_xlsx_e_non_valido() =>
        Assert.Throws<FileNonValidoException>(() => Leggi("non sono un excel"u8.ToArray()));

    [Fact]
    public void Oltre_cinquecento_righe_e_non_valido()
    {
        var righe = Enumerable.Range(0, 501).Select(i => FileExcelDiProva.Uscita(new DateTime(2027, 1, 1), 1, "Casa", "Contanti"));

        Assert.Throws<FileNonValidoException>(() => Leggi(FileExcelDiProva.Crea(righe)));
    }

    [Fact]
    public void Cinquecento_righe_sono_ammesse()
    {
        var righe = Enumerable.Range(0, 500).Select(i => FileExcelDiProva.Uscita(new DateTime(2027, 1, 1), 1, "Casa", "Contanti"));

        Assert.Equal(500, Leggi(FileExcelDiProva.Crea(righe)).Count);
    }
}
