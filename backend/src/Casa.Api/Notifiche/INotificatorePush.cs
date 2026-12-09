using System.Collections.Concurrent;
using Casa.Domain.Promemoria;

namespace Casa.Api.Notifiche;

public enum EsitoToken
{
    Inviato,

    /// <summary>Token non più registrato o non valido: il dispositivo va rimosso.</summary>
    NonValido,

    /// <summary>Errore temporaneo o sconosciuto: il dispositivo resta.</summary>
    Errore,
}

public sealed record EsitoInvio(string Token, EsitoToken Esito);

/// <summary>Invio di una notifica push a un insieme di token, con l'esito per ciascuno.</summary>
public interface INotificatorePush
{
    Task<IReadOnlyList<EsitoInvio>> InviaAsync(IReadOnlyList<string> token, MessaggioPush messaggio, CancellationToken ct);
}

/// <summary>
/// Notificatore per lo sviluppo locale e i test (<c>Notifiche:Modalita = Finta</c>): non invia nulla,
/// registra i messaggi. I token in <see cref="TokenNonValidi"/> risultano non più registrati.
/// </summary>
public sealed class NotificatoreFinto(ILogger<NotificatoreFinto> logger) : INotificatorePush
{
    public sealed record Invio(string Token, MessaggioPush Messaggio);

    public ConcurrentQueue<Invio> Inviati { get; } = new();

    public ConcurrentDictionary<string, bool> TokenNonValidi { get; } = new();

    public Task<IReadOnlyList<EsitoInvio>> InviaAsync(IReadOnlyList<string> token, MessaggioPush messaggio, CancellationToken ct)
    {
        var esiti = new List<EsitoInvio>(token.Count);
        foreach (var t in token)
        {
            if (TokenNonValidi.ContainsKey(t))
            {
                esiti.Add(new EsitoInvio(t, EsitoToken.NonValido));
                continue;
            }
            Inviati.Enqueue(new Invio(t, messaggio));
            esiti.Add(new EsitoInvio(t, EsitoToken.Inviato));
        }
        logger.LogInformation("Notifica finta \"{Titolo}\" a {Numero} dispositivi: {Testo}", messaggio.Titolo, token.Count, messaggio.Testo);
        return Task.FromResult<IReadOnlyList<EsitoInvio>>(esiti);
    }
}
