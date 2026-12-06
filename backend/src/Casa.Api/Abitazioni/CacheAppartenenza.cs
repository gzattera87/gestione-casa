using Casa.Domain;
using Microsoft.Extensions.Caching.Memory;

namespace Casa.Api.Abitazioni;

/// <summary>
/// Cache breve dell'appartenenza (utente, abitazione) → ruolo. Si memorizzano solo
/// le appartenenze esistenti; chi modifica i membri deve chiamare <see cref="Invalida"/>.
/// </summary>
public sealed class CacheAppartenenza(IMemoryCache cache)
{
    public static readonly TimeSpan Durata = TimeSpan.FromSeconds(60);

    public async Task<RuoloAbitazione?> OttieniRuoloAsync(
        int utenteId,
        int abitazioneId,
        Func<CancellationToken, Task<RuoloAbitazione?>> carica,
        CancellationToken cancellationToken)
    {
        var chiave = Chiave(utenteId, abitazioneId);
        if (cache.TryGetValue(chiave, out RuoloAbitazione ruolo))
        {
            return ruolo;
        }

        var caricato = await carica(cancellationToken);
        if (caricato is not null)
        {
            cache.Set(chiave, caricato.Value, Durata);
        }
        return caricato;
    }

    public void Invalida(int utenteId, int abitazioneId) => cache.Remove(Chiave(utenteId, abitazioneId));

    private static (string, int, int) Chiave(int utenteId, int abitazioneId) => ("membro", utenteId, abitazioneId);
}
