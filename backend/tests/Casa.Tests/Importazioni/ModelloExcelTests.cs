using ClosedXML.Excel;
using Casa.Api.Importazioni;

namespace Casa.Tests.Importazioni;

// 1.1 — Scenari "Scarico del modello" e "Menu a tendina aggiornati"
public sealed class ModelloExcelTests
{
    private static XLWorkbook Apri(ElenchiModello elenchi) => new(new MemoryStream(GeneratoreModello.Genera(elenchi)));

    private static readonly ElenchiModello Elenchi = new(["Stipendio"], ["Spesa alimentare", "Casa"], ["Conto corrente", "Contanti"], ["Esselunga"]);

    [Fact]
    public void Contiene_le_sette_intestazioni_e_il_foglio_di_istruzioni()
    {
        using var cartella = Apri(Elenchi);

        var movimenti = cartella.Worksheet("Movimenti");
        var titoli = Enumerable.Range(1, 7).Select(c => movimenti.Cell(1, c).GetString()).ToArray();
        Assert.Equal(["Data", "Tipo", "Importo", "Categoria", "Modalità di pagamento", "Fornitore", "Descrizione"], titoli);
        Assert.True(cartella.Worksheets.Contains("Istruzioni"));
        Assert.Equal(XLWorksheetVisibility.Hidden, cartella.Worksheet("Elenchi").Visibility);
    }

    [Fact]
    public void Ha_formati_di_data_e_importo_e_tendine_su_tipo_categoria_modalita_e_fornitore()
    {
        using var cartella = Apri(Elenchi);
        var movimenti = cartella.Worksheet("Movimenti");

        Assert.Equal("dd/mm/yyyy", movimenti.Cell(2, 1).Style.DateFormat.Format);
        Assert.Equal("#,##0.00", movimenti.Cell(2, 3).Style.NumberFormat.Format);
        foreach (var colonna in new[] { 2, 4, 5, 6 })
        {
            var validazione = movimenti.Cell(2, colonna).GetDataValidation();
            Assert.NotNull(validazione);
            Assert.Equal(XLAllowedValues.List, validazione!.AllowedValues);
        }
        Assert.False(movimenti.Cell(2, 1).HasDataValidation);
    }

    [Fact]
    public void Gli_elenchi_contengono_solo_i_valori_passati()
    {
        using var cartella = Apri(Elenchi);
        var elenchi = cartella.Worksheet("Elenchi");

        var categorie = elenchi.Column(2).CellsUsed().Skip(1).Select(c => c.GetString()).ToList();
        Assert.Equal(["Stipendio", "Spesa alimentare", "Casa"], categorie);
        Assert.DoesNotContain("Vecchia", categorie);
        Assert.Equal(["Esselunga"], elenchi.Column(6).CellsUsed().Skip(1).Select(c => c.GetString()));
    }
}
