using Casa.Api.Anagrafiche;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Dashboard;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Movimenti;

/// <summary>
/// La casa di Mario con Anna membro, i due conti personali e le modalità "Bonifico Mario",
/// "Bancomat Mario" e "Bonifico Anna". <see cref="Mario"/> e <see cref="Anna"/> sono la stessa
/// abitazione vista dai due utenti.
/// </summary>
public sealed record Famiglia(
    CasaDiProva Mario, CasaDiProva Anna, int ContoMario, int ContoAnna, int BonificoMario, int BancomatMario, int BonificoAnna);

public abstract class VisibilitaEntrateTestBase(DatabaseFixture database) : DashboardTestBase(database)
{
    protected async Task<Famiglia> NuovaFamigliaAsync()
    {
        var casa = await NuovaCasaAsync("Mario");
        var anna = await AggiungiMembroAsync(casa, "Anna");
        var annaInCasa = await ClientAnagrafiche.PerAbitazioneAsync(anna.Http, casa.Client.AbitazioneId);

        var contoMario = await casa.Client.CreaContoAsync("Conto Mario", casa.Client.UtenteId);
        var contoAnna = await casa.Client.CreaContoAsync("Conto Anna", anna.UtenteId);
        var bonificoMario = await ModalitaAsync(casa, "Bonifico Mario", TipoModalita.Conto, contoMario.Id);
        var bancomatMario = await ModalitaAsync(casa, "Bancomat Mario", TipoModalita.Carta, contoMario.Id);
        var bonificoAnna = await ModalitaAsync(casa, "Bonifico Anna", TipoModalita.Conto, contoAnna.Id);

        return new Famiglia(
            await CaricaAsync(casa.Client), await CaricaAsync(annaInCasa),
            contoMario.Id, contoAnna.Id, bonificoMario, bancomatMario, bonificoAnna);
    }

    private static async Task<int> ModalitaAsync(CasaDiProva casa, string nome, TipoModalita tipo, int contoId) =>
        (await casa.Client.CreaModalitaAsync(new ModalitaPagamentoRichiesta(nome, tipo, ContoId: contoId))).Id;
}
