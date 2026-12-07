using System.Net;
using Casa.Api.Movimenti;
using Casa.Domain;
using Casa.Tests.Anagrafiche;
using Casa.Tests.Infrastruttura;

namespace Casa.Tests.Movimenti;

// 4.6 — Due membri vedono e modificano gli stessi movimenti; filtro per membro
public sealed class CondivisioneMovimentiTests(DatabaseFixture database) : MovimentiTestBase(database)
{
    [Fact]
    public async Task Due_membri_vedono_e_modificano_gli_stessi_movimenti_e_filtrano_per_autore()
    {
        var anna = await NuovaCasaAsync("Anna");
        var marioClient = await ClientAnagrafiche.CreaAsync(Factory.ClientPer(TokenDiProva.NuovoUid(), nome: "Mario"));
        await ConDbAsync(async db =>
        {
            db.MembriAbitazione.Add(new MembroAbitazione
            {
                AbitazioneId = anna.Client.AbitazioneId,
                UtenteId = marioClient.UtenteId,
                Ruolo = RuoloAbitazione.Membro,
            });
            return await db.SaveChangesAsync();
        });
        // Mario lavora sulla casa di Anna: stessi URL, il proprio token.
        var mario = new { Http = marioClient.Http, Id = marioClient.UtenteId };

        var spesaAnna = await anna.UscitaAsync(40m, Gennaio10);
        var risposta = await mario.Http.PostAsync(anna.Movimenti, System.Net.Http.Json.JsonContent.Create(
            new MovimentoRichiesta(TipoMovimento.Uscita, Gennaio10, 15m, anna.Categoria("Trasporti"), anna.Conto),
            options: ClientAnagrafiche.Json));
        Assert.Equal(HttpStatusCode.Created, risposta.StatusCode);

        // Mario modifica il movimento di Anna: l'autore resta Anna.
        var modifica = await mario.Http.PutAsync($"{anna.Movimenti}/{spesaAnna.Id}", System.Net.Http.Json.JsonContent.Create(
            new MovimentoRichiesta(TipoMovimento.Uscita, Gennaio10, 42m, anna.Categoria("Spesa alimentare"), anna.Conto),
            options: ClientAnagrafiche.Json));
        Assert.Equal(HttpStatusCode.OK, modifica.StatusCode);

        var tutti = await anna.MeseAsync(2027, 1);
        var diAnna = await anna.MeseAsync(2027, 1, $"&creatoDa={anna.Client.UtenteId}");
        var diMario = await anna.MeseAsync(2027, 1, $"&creatoDa={mario.Id}");

        Assert.Equal(2, tutti.Movimenti.Count);
        var movimentoAnna = Assert.Single(diAnna.Movimenti);
        Assert.Equal(42m, movimentoAnna.Importo);
        Assert.Equal("Anna", movimentoAnna.CreatoDaNome);
        Assert.Equal(42m, diAnna.TotaleUscite);
        Assert.Equal("Mario", Assert.Single(diMario.Movimenti).CreatoDaNome);
        Assert.Equal(15m, diMario.TotaleUscite);
    }
}
