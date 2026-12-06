using Casa.Domain.Contesto;

namespace Casa.Infrastructure.Contesto;

/// <summary>Implementazione scoped (una per richiesta) di <see cref="IUtenteCorrente"/>.</summary>
public sealed class UtenteCorrente : IUtenteCorrente
{
    private int _id;

    public bool Impostato { get; private set; }

    public int Id => Impostato ? _id : throw new InvalidOperationException("Utente corrente non impostato.");

    public void Imposta(int id)
    {
        _id = id;
        Impostato = true;
    }
}
