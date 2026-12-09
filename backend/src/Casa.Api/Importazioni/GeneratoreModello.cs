using ClosedXML.Excel;

namespace Casa.Api.Importazioni;

/// <summary>Valori attivi dell'abitazione proposti come menu a tendina nel modello.</summary>
public sealed record ElenchiModello(
    IReadOnlyList<string> CategorieEntrata,
    IReadOnlyList<string> CategorieUscita,
    IReadOnlyList<string> Modalita,
    IReadOnlyList<string> Fornitori);

/// <summary>Costruisce al volo il modello Excel di importazione dei movimenti.</summary>
public static class GeneratoreModello
{
    public const string FoglioMovimenti = "Movimenti";
    public const string FoglioElenchi = "Elenchi";
    public const string FoglioIstruzioni = "Istruzioni";
    public const string TipoEntrata = "Entrata";
    public const string TipoUscita = "Uscita";
    public const int RigheFormattate = 100;
    public const int RigheMassime = 500;

    public static readonly string[] Intestazioni =
        ["Data", "Tipo", "Importo", "Categoria", "Modalità di pagamento", "Fornitore", "Descrizione"];

    public static byte[] Genera(ElenchiModello elenchi)
    {
        using var cartella = new XLWorkbook();
        var movimenti = cartella.Worksheets.Add(FoglioMovimenti);
        var lista = cartella.Worksheets.Add(FoglioElenchi);
        var istruzioni = cartella.Worksheets.Add(FoglioIstruzioni);

        var categorie = elenchi.CategorieEntrata.Concat(elenchi.CategorieUscita).ToList();
        ScriviColonna(lista, 1, "Tipo", [TipoEntrata, TipoUscita]);
        ScriviColonna(lista, 2, "Categorie", categorie);
        ScriviColonna(lista, 3, "Categorie entrata", elenchi.CategorieEntrata);
        ScriviColonna(lista, 4, "Categorie uscita", elenchi.CategorieUscita);
        ScriviColonna(lista, 5, "Modalità", elenchi.Modalita);
        ScriviColonna(lista, 6, "Fornitori", elenchi.Fornitori);

        for (var i = 0; i < Intestazioni.Length; i++)
        {
            movimenti.Cell(1, i + 1).Value = Intestazioni[i];
        }
        var intestazione = movimenti.Range(1, 1, 1, Intestazioni.Length);
        intestazione.Style.Font.Bold = true;
        intestazione.Style.Fill.BackgroundColor = XLColor.LightGray;
        movimenti.SheetView.FreezeRows(1);

        movimenti.Range(2, 1, RigheFormattate + 1, 1).Style.DateFormat.Format = "dd/mm/yyyy";
        movimenti.Range(2, 3, RigheFormattate + 1, 3).Style.NumberFormat.Format = "#,##0.00";

        Tendina(movimenti, 2, lista, 1, 2);
        Tendina(movimenti, 4, lista, 2, Math.Max(2, categorie.Count + 1));
        Tendina(movimenti, 5, lista, 5, Math.Max(2, elenchi.Modalita.Count + 1));
        Tendina(movimenti, 6, lista, 6, Math.Max(2, elenchi.Fornitori.Count + 1));

        movimenti.Columns().AdjustToContents();
        movimenti.Column(1).Width = 12;
        movimenti.Column(4).Width = Math.Max(movimenti.Column(4).Width, 24);
        movimenti.Column(5).Width = Math.Max(movimenti.Column(5).Width, 24);

        ScriviIstruzioni(istruzioni);
        lista.Hide();

        using var flusso = new MemoryStream();
        cartella.SaveAs(flusso);
        return flusso.ToArray();
    }

    private static void ScriviColonna(IXLWorksheet foglio, int colonna, string titolo, IReadOnlyList<string> valori)
    {
        foglio.Cell(1, colonna).Value = titolo;
        for (var i = 0; i < valori.Count; i++)
        {
            foglio.Cell(i + 2, colonna).Value = valori[i];
        }
    }

    private static void Tendina(IXLWorksheet movimenti, int colonna, IXLWorksheet lista, int colonnaLista, int ultimaRigaLista)
    {
        var validazione = movimenti.Range(2, colonna, RigheFormattate + 1, colonna).CreateDataValidation();
        validazione.List(lista.Range(2, colonnaLista, ultimaRigaLista, colonnaLista), true);
        // Il server resta l'unica fonte di verità: la tendina avvisa ma non impedisce di digitare.
        validazione.ErrorStyle = XLErrorStyle.Warning;
    }

    private static void ScriviIstruzioni(IXLWorksheet foglio)
    {
        string[] righe =
        [
            "Come compilare il foglio «Movimenti»",
            "",
            "• Una riga per ogni movimento; le righe completamente vuote sono ignorate.",
            "• Data: una data di Excel oppure il testo gg/mm/aaaa (es. 25/12/2026).",
            "• Tipo: Entrata oppure Uscita.",
            "• Importo: un numero positivo con al massimo due decimali (il segno lo dà il tipo). Se scritto come testo: 1.234,50.",
            "• Categoria: una categoria attiva dello stesso tipo del movimento (usa il menu a tendina).",
            "• Modalità di pagamento: una modalità attiva dell'abitazione.",
            "• Fornitore: facoltativo; se indicato deve essere un fornitore attivo.",
            "• Descrizione: facoltativa, al massimo 200 caratteri.",
            "",
            $"Limiti: file .xlsx fino a 1 MB e {RigheMassime} righe.",
            "Non cambiare i nomi delle colonne nella prima riga: puoi però riordinarle.",
            "Giroconti, ripartizione della spesa e pagamento delle bollette si registrano dall'app.",
        ];
        for (var i = 0; i < righe.Length; i++)
        {
            foglio.Cell(i + 1, 1).Value = righe[i];
        }
        foglio.Cell(1, 1).Style.Font.Bold = true;
        foglio.Column(1).Width = 110;
    }
}
