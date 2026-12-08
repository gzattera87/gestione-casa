using System.Net.Http.Json;
using Casa.Api.Bollette;
using Casa.Api.Dashboard;
using Casa.Api.Utenze;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Bollette;
using Casa.Tests.Infrastruttura;
using Casa.Tests.Movimenti;

namespace Casa.Tests.Dashboard;

/// <summary>Casa di prova con le API della dashboard.</summary>
public static class CasaDashboard
{
    public static string Dashboard(this CasaDiProva casa, string risorsa) =>
        $"/api/v1/abitazioni/{casa.Client.AbitazioneId}/dashboard/{risorsa}";

    public static async Task<SpeseAnnoDto> SpeseAsync(this CasaDiProva casa, int anno) =>
        (await casa.Client.Http.GetFromJsonAsync<SpeseAnnoDto>($"{casa.Dashboard("spese")}?anno={anno}", ClientAnagrafiche.Json))!;

    public static async Task<UtenzeAnnoDto> UtenzeAnnoAsync(this CasaDiProva casa, int anno) =>
        (await casa.Client.Http.GetFromJsonAsync<UtenzeAnnoDto>($"{casa.Dashboard("utenze")}?anno={anno}", ClientAnagrafiche.Json))!;

    public static async Task<CostiUnitariDto> CostiUnitariAsync(this CasaDiProva casa, string query) =>
        (await casa.Client.Http.GetFromJsonAsync<CostiUnitariDto>(casa.Dashboard("costi-unitari") + query, ClientAnagrafiche.Json))!;

    public static Task<UtenzaDto> GasAsync(this CasaDiProva casa, string nome = "Gas") =>
        casa.CreaUtenzaAsync(new UtenzaRichiesta(nome, TipoUtenza.Gas));

    public static Task<UtenzaDto> InternetAsync(this CasaDiProva casa) =>
        casa.CreaUtenzaAsync(new UtenzaRichiesta("Fibra", TipoUtenza.Internet));

    /// <summary>Bolletta con scadenza un mese dopo la fine del periodo.</summary>
    public static Task<BollettaDto> BollettaAsync(
        this CasaDiProva casa, int utenzaId, DateOnly dal, DateOnly al, decimal importo, decimal? consumo = null) =>
        casa.CreaBollettaAsync(new BollettaRichiesta(utenzaId, dal, al, importo, al.AddMonths(1), Consumo: consumo));
}

public abstract class DashboardTestBase(DatabaseFixture database) : BolletteTestBase(database)
{
    /// <summary>Aggiunge un utente come membro della casa e ne restituisce il client.</summary>
    protected async Task<ClientAnagrafiche> AggiungiMembroAsync(CasaDiProva casa, string nome)
    {
        var client = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), nome: nome));
        await ConDbAsync(async db =>
        {
            db.MembriAbitazione.Add(new MembroAbitazione
            {
                AbitazioneId = casa.Client.AbitazioneId,
                UtenteId = client.UtenteId,
                Ruolo = RuoloAbitazione.Membro,
            });
            return await db.SaveChangesAsync();
        });
        return client;
    }
}
