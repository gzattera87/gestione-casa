using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Casa.Api.Importazioni;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;
using Microsoft.EntityFrameworkCore;

namespace Casa.Tests.Importazioni;

// 1.2, 2.2, 2.3, 3.1 — modello, anteprima e conferma dell'importazione
public sealed class ImportazioneTests(DatabaseFixture database) : VisibilitaEntrateTestBase(database)
{
    private static string Base(CasaDiProva casa) => $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/importazioni";

    private static DateTime G(int giorno) => new(2027, 1, giorno);

    private static async Task<HttpResponseMessage> AnteprimaRawAsync(CasaDiProva casa, byte[] file, string nome = "movimenti.xlsx")
    {
        using var contenuto = new MultipartFormDataContent();
        var parte = new ByteArrayContent(file);
        parte.Headers.ContentType = new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        contenuto.Add(parte, "file", nome);
        return await casa.Client.Http.PostAsync($"{Base(casa)}/anteprima", contenuto);
    }

    private static async Task<AnteprimaImportazioneDto> AnteprimaAsync(CasaDiProva casa, params object?[][] righe)
    {
        var risposta = await AnteprimaRawAsync(casa, FileExcelDiProva.Crea(righe));
        risposta.EnsureSuccessStatusCode();
        return (await risposta.Content.ReadFromJsonAsync<AnteprimaImportazioneDto>(ClientAnagrafiche.Json))!;
    }

    private static Task<HttpResponseMessage> ConfermaAsync(CasaDiProva casa, IEnumerable<DatiImportazione> righe) =>
        casa.Client.PostAsync($"{Base(casa)}/conferma", new ConfermaImportazioneRichiesta([.. righe]));

    private Task<int> ConteggioMovimentiAsync(CasaDiProva casa) =>
        ConDbAsync(db => db.Movimenti.IgnoreQueryFilters().CountAsync(m => m.AbitazioneId == casa.Client.AbitazioneId));


    private static Task UsaCategoriaAsync(CasaDiProva casa, int categoriaId) =>
        casa.CreaAsync(new MovimentoRichiesta(TipoMovimento.Uscita, new DateOnly(2026, 12, 1), 1m, categoriaId, casa.Conto));

    /// <summary>Categoria usata da un movimento e poi eliminata: resta nell'anagrafica ma disattivata.</summary>
    private static async Task CreaCategoriaDisattivataAsync(CasaDiProva casa, string nome)
    {
        var categoria = await casa.Client.CreaCategoriaAsync(nome);
        await UsaCategoriaAsync(casa, categoria.Id);
        (await casa.Client.Http.DeleteAsync($"{casa.Client.Categorie}/{categoria.Id}")).EnsureSuccessStatusCode();
    }
    // ---- Modello

    [Fact]
    public async Task Il_modello_e_un_xlsx_con_le_anagrafiche_attive()
    {
        var casa = await NuovaCasaAsync();
        await CreaCategoriaDisattivataAsync(casa, "Vecchia");

        var risposta = await casa.Client.Http.GetAsync($"{Base(casa)}/modello");

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(ImportazioneEndpoints.ContentTypeXlsx, risposta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("modello-movimenti.xlsx", risposta.Content.Headers.ContentDisposition?.FileName);
        using var cartella = new XLWorkbook(await risposta.Content.ReadAsStreamAsync());
        var categorie = cartella.Worksheet("Elenchi").Column(2).CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains("Spesa alimentare", categorie);
        Assert.DoesNotContain("Vecchia", categorie);
        Assert.Contains("Conto corrente", cartella.Worksheet("Elenchi").Column(5).CellsUsed().Select(c => c.GetString()));
    }

    [Fact]
    public async Task Il_modello_di_un_altra_abitazione_risponde_404()
    {
        var mia = await NuovaCasaAsync("Anna");
        var altra = await NuovaCasaAsync("Mario");

        var risposta = await mia.Client.Http.GetAsync($"/api/v1/abitazioni/{altra.Client.AbitazioneId}/importazioni/modello");

        Assert.Equal(HttpStatusCode.NotFound, risposta.StatusCode);
    }

    // ---- Anteprima

    [Fact]
    public async Task File_valido_mostra_le_righe_valide_con_i_totali_e_non_crea_movimenti()
    {
        var casa = await NuovaCasaAsync();
        var righe = Enumerable.Range(1, 11).Select(i => FileExcelDiProva.Uscita(G(i), 10, "Spesa alimentare", "Conto corrente")).ToList();
        righe.Add([G(12), "Entrata", 1500.5, "Stipendio", "Conto corrente", null, null]);

        var anteprima = await AnteprimaAsync(casa, [.. righe]);

        Assert.Equal(12, anteprima.Righe.Count);
        Assert.All(anteprima.Righe, r => Assert.Equal(StatoRigaImportazione.Valida, r.Stato));
        Assert.Equal(110m, anteprima.Totali.Uscite);
        Assert.Equal(1500.5m, anteprima.Totali.Entrate);
        Assert.Equal(0, anteprima.RigheErrore);
        Assert.Equal(0, await ConteggioMovimentiAsync(casa));
    }

    [Fact]
    public async Task Riga_con_categoria_sconosciuta_e_importo_negativo_ha_due_motivi()
    {
        var casa = await NuovaCasaAsync();

        var anteprima = await AnteprimaAsync(casa,
            FileExcelDiProva.Uscita(G(1), 10, "Spesa alimentare", "Conto corrente"),
            FileExcelDiProva.Uscita(G(2), -5, "Inesistente", "Conto corrente"));

        var errata = anteprima.Righe[1];
        Assert.Equal(3, errata.Riga);
        Assert.Equal(StatoRigaImportazione.Errore, errata.Stato);
        Assert.Equal(2, errata.Errori.Count);
        Assert.Null(errata.Dati);
        Assert.Equal(1, anteprima.RigheErrore);
    }

    [Fact]
    public async Task Categoria_di_tipo_diverso_e_errore()
    {
        var casa = await NuovaCasaAsync();

        var anteprima = await AnteprimaAsync(casa, FileExcelDiProva.Uscita(G(1), 10, "Stipendio", "Conto corrente"));

        Assert.Equal(StatoRigaImportazione.Errore, anteprima.Righe[0].Stato);
    }

    [Fact]
    public async Task Anagrafica_disattivata_o_nome_con_maiuscole_diverse()
    {
        var casa = await NuovaCasaAsync();
        await CreaCategoriaDisattivataAsync(casa, "Vecchia");

        var anteprima = await AnteprimaAsync(casa,
            FileExcelDiProva.Uscita(G(2), 10, "Vecchia", "Conto corrente"),
            FileExcelDiProva.Uscita(G(3), 10, "  SPESA ALIMENTARE ", "conto CORRENTE"));

        Assert.Equal(StatoRigaImportazione.Errore, anteprima.Righe[0].Stato);
        Assert.Equal(StatoRigaImportazione.Valida, anteprima.Righe[1].Stato);
    }

    [Fact]
    public async Task Fornitore_sconosciuto_e_errore_e_quello_noto_e_associato()
    {
        var casa = await NuovaCasaAsync();
        var fornitore = await casa.Client.CreaFornitoreAsync("Esselunga");

        var anteprima = await AnteprimaAsync(casa,
            FileExcelDiProva.Uscita(G(1), 10, "Spesa alimentare", "Conto corrente", "Esselunga"),
            FileExcelDiProva.Uscita(G(2), 10, "Spesa alimentare", "Conto corrente", "Nessuno"));

        Assert.Equal(fornitore.Id, anteprima.Righe[0].Dati!.FornitoreId);
        Assert.Equal(StatoRigaImportazione.Errore, anteprima.Righe[1].Stato);
    }

    [Fact]
    public async Task Possibile_duplicato_e_segnalato_e_ogni_esistente_copre_una_sola_riga()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(10m, new DateOnly(2027, 1, 5));
        var uguale = FileExcelDiProva.Uscita(G(5), 10, "Spesa alimentare", "Conto corrente");

        var anteprima = await AnteprimaAsync(casa, uguale, uguale, FileExcelDiProva.Uscita(G(6), 10, "Spesa alimentare", "Conto corrente"));

        Assert.Equal(
            [StatoRigaImportazione.PossibileDuplicato, StatoRigaImportazione.Valida, StatoRigaImportazione.Valida],
            anteprima.Righe.Select(r => r.Stato));
        Assert.Equal(0, anteprima.RigheErrore);
    }

    [Fact]
    public async Task File_non_valido_risponde_400()
    {
        var casa = await NuovaCasaAsync();

        var nonExcel = await AnteprimaRawAsync(casa, "testo"u8.ToArray());
        var estensione = await AnteprimaRawAsync(casa, FileExcelDiProva.Crea([]), "movimenti.csv");
        var senzaColonne = await AnteprimaRawAsync(casa, FileExcelDiProva.Crea([], ["Data", "Importo"]));

        Assert.Equal(HttpStatusCode.BadRequest, nonExcel.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, estensione.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, senzaColonne.StatusCode);
        Assert.Contains("file", await senzaColonne.Content.ReadAsStringAsync());
    }


    // 3.2 — nessun file temporaneo: il file caricato resta in memoria
    [Fact]
    public async Task L_anteprima_non_scrive_file_temporanei()
    {
        var casa = await NuovaCasaAsync();
        var temp = Path.GetTempPath();
        var prima = Directory.GetFiles(temp).ToHashSet();
        var righe = Enumerable.Range(0, 400).Select(i => FileExcelDiProva.Uscita(G(1 + i % 28), 10, "Spesa alimentare", "Conto corrente", descrizione: new string('x', 150) + i));
        var file = FileExcelDiProva.Crea(righe);

        var risposta = await AnteprimaRawAsync(casa, file);

        risposta.EnsureSuccessStatusCode();
        Assert.DoesNotContain(Directory.GetFiles(temp), f => !prima.Contains(f) && Path.GetFileName(f).StartsWith("ASPNETCORE", StringComparison.OrdinalIgnoreCase));
    }
    // ---- Conferma

    [Fact]
    public async Task Conferma_crea_i_movimenti_con_autore_e_senza_ripartizione_e_compaiono_nel_mese()
    {
        var casa = await NuovaCasaAsync();
        var anteprima = await AnteprimaAsync(casa,
            FileExcelDiProva.Uscita(G(3), 20.5, "Spesa alimentare", "Conto corrente", descrizione: "  Pane  "),
            [G(4), "Entrata", 100, "Stipendio", "Conto corrente", null, null]);

        var risposta = await ConfermaAsync(casa, anteprima.Righe.Select(r => r.Dati!));

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(2, (await risposta.Content.ReadFromJsonAsync<EsitoImportazioneDto>(ClientAnagrafiche.Json))!.Creati);
        var mese = await casa.MeseAsync(2027, 1);
        Assert.Equal(2, mese.Movimenti.Count);
        Assert.Equal(20.5m, mese.TotaleUscite);
        Assert.Equal(100m, mese.TotaleEntrate);
        Assert.All(mese.Movimenti, m => Assert.Equal(casa.Client.UtenteId, m.CreatoDaUtenteId));
        Assert.All(mese.Movimenti, m => Assert.Null(m.Divisione));
        Assert.All(mese.Movimenti, m => Assert.Null(m.PagatoDaUtenteId));
        Assert.Contains(mese.Movimenti, m => m.Descrizione == "Pane");
    }

    [Fact]
    public async Task Anagrafica_disattivata_tra_anteprima_e_conferma_risponde_400_e_non_salva()
    {
        var casa = await NuovaCasaAsync();
        var nuova = await casa.Client.CreaCategoriaAsync("Temporanea");
        await UsaCategoriaAsync(casa, nuova.Id);
        var anteprima = await AnteprimaAsync(casa,
            FileExcelDiProva.Uscita(G(1), 10, "Spesa alimentare", "Conto corrente"),
            FileExcelDiProva.Uscita(G(2), 10, "Temporanea", "Conto corrente"));
        (await casa.Client.Http.DeleteAsync($"{casa.Client.Categorie}/{nuova.Id}")).EnsureSuccessStatusCode();

        var risposta = await ConfermaAsync(casa, anteprima.Righe.Select(r => r.Dati!));

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Contains("riga 3", await risposta.Content.ReadAsStringAsync());
        Assert.Equal(1, await ConteggioMovimentiAsync(casa)); // solo quello usato per rendere la categoria "in uso"
    }

    [Fact]
    public async Task Duplicato_incluso_consapevolmente_viene_creato()
    {
        var casa = await NuovaCasaAsync();
        await casa.UscitaAsync(10m, new DateOnly(2027, 1, 5));
        var anteprima = await AnteprimaAsync(casa, FileExcelDiProva.Uscita(G(5), 10, "Spesa alimentare", "Conto corrente"));
        Assert.Equal(StatoRigaImportazione.PossibileDuplicato, anteprima.Righe[0].Stato);

        var risposta = await ConfermaAsync(casa, [anteprima.Righe[0].Dati!]);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
        Assert.Equal(2, (await casa.MeseAsync(2027, 1)).Movimenti.Count);
    }

    [Fact]
    public async Task Conferma_con_lista_vuota_risponde_400()
    {
        var casa = await NuovaCasaAsync();

        var risposta = await ConfermaAsync(casa, []);

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
    }

    [Fact]
    public async Task Conferma_non_si_fida_del_client()
    {
        var casa = await NuovaCasaAsync();
        var altra = await NuovaCasaAsync("Mario");
        var estranea = new DatiImportazione(new DateOnly(2027, 1, 1), TipoMovimento.Uscita, 10m, altra.Categoria("Casa"), casa.Conto, null, null);
        var giroconto = new DatiImportazione(new DateOnly(2027, 1, 1), TipoMovimento.Giroconto, 10m, casa.Categoria("Casa"), casa.Conto, null, null);
        var decimali = new DatiImportazione(new DateOnly(2027, 1, 1), TipoMovimento.Uscita, 10.123m, casa.Categoria("Casa"), casa.Conto, null, null);

        var risposta = await ConfermaAsync(casa, [estranea, giroconto, decimali]);

        Assert.Equal(HttpStatusCode.BadRequest, risposta.StatusCode);
        Assert.Equal(0, await ConteggioMovimentiAsync(casa));
    }

    // ---- Entrate sulle modalità di altri

    [Fact]
    public async Task L_entrata_sulla_modalita_di_un_altro_membro_e_scartata()
    {
        var f = await NuovaFamigliaAsync();
        object?[] entrata = [G(5), "Entrata", 100, "Stipendio", "Bonifico Mario", null, null];
        var uscita = FileExcelDiProva.Uscita(G(6), 10, "Spesa alimentare", "Bancomat Mario");

        var diAnna = await AnteprimaAsync(f.Anna, entrata, uscita);
        var diMario = await AnteprimaAsync(f.Mario, entrata);

        Assert.Equal(StatoRigaImportazione.Errore, diAnna.Righe[0].Stato);
        Assert.Contains("di un altro membro", Assert.Single(diAnna.Righe[0].Errori));
        Assert.Equal(StatoRigaImportazione.Valida, diAnna.Righe[1].Stato);
        var valida = Assert.Single(diMario.Righe);
        Assert.Equal(StatoRigaImportazione.Valida, valida.Stato);

        // Anche in conferma: i dati validi per Mario non lo sono per Anna.
        var rifiutata = await ConfermaAsync(f.Anna, [valida.Dati!]);
        Assert.Equal(HttpStatusCode.BadRequest, rifiutata.StatusCode);
        Assert.Equal(0, await ConteggioMovimentiAsync(f.Anna));
        Assert.Equal(HttpStatusCode.OK, (await ConfermaAsync(f.Mario, [valida.Dati!])).StatusCode);
    }
}

internal static class DateExtensions
{
    public static DateOnly ToDateOnly(this DateTime d) => DateOnly.FromDateTime(d);
}
