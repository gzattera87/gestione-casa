using Casa.Domain;
using Casa.Domain.Contesto;

namespace Casa.Infrastructure.Contesto;

/// <summary>Implementazione scoped (una per richiesta) di <see cref="IAbitazioneCorrente"/>.</summary>
public sealed class AbitazioneCorrente : IAbitazioneCorrente
{
    private int _id;
    private RuoloAbitazione _ruolo;

    public bool Impostata { get; private set; }

    public int Id => Impostata ? _id : throw new InvalidOperationException("Abitazione corrente non impostata.");

    public RuoloAbitazione Ruolo => Impostata ? _ruolo : throw new InvalidOperationException("Abitazione corrente non impostata.");

    public void Imposta(int id, RuoloAbitazione ruolo)
    {
        _id = id;
        _ruolo = ruolo;
        Impostata = true;
    }
}
