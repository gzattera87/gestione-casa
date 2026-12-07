using Casa.Domain;
using Casa.Infrastructure.Contesto;

namespace Casa.Infrastructure.Abitazioni;

/// <summary>
/// Crea un'abitazione con il suo primo membro, Amministratore, e i dati iniziali
/// (<see cref="IDatiInizialiAbitazione"/>). Va chiamato dentro una transazione aperta dal
/// chiamante; al termine la nuova abitazione è quella corrente dello scope.
/// </summary>
public sealed class CreazioneAbitazione(
    CasaDbContext db,
    AbitazioneCorrente abitazioneCorrente,
    IEnumerable<IDatiInizialiAbitazione> datiIniziali)
{
    public async Task<Abitazione> CreaAsync(
        Utente amministratore,
        string nome,
        string? indirizzo,
        CancellationToken cancellationToken)
    {
        var abitazione = new Abitazione { Nome = nome, Indirizzo = indirizzo };
        db.MembriAbitazione.Add(new MembroAbitazione
        {
            Utente = amministratore,
            Abitazione = abitazione,
            Ruolo = RuoloAbitazione.Amministratore,
        });
        await db.SaveChangesAsync(cancellationToken);

        abitazioneCorrente.Imposta(abitazione.Id, RuoloAbitazione.Amministratore);
        foreach (var dati in datiIniziali)
        {
            await dati.CreaAsync(db, abitazione, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);

        return abitazione;
    }
}
