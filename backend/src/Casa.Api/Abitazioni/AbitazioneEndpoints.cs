namespace Casa.Api.Abitazioni;

/// <summary>
/// Modulo di endpoint annidati sotto /api/v1/abitazioni/{abitazioneId}. Ogni modulo
/// registrato nel DI riceve il gruppo, che verifica già l'appartenenza dell'utente.
/// </summary>
public interface IModuloAbitazione
{
    void Map(RouteGroupBuilder abitazione);
}

public static class AbitazioneEndpoints
{
    public static RouteGroupBuilder MapAbitazione(this RouteGroupBuilder v1, IServiceProvider services)
    {
        var abitazione = v1.MapGroup("/abitazioni/{abitazioneId:int}")
            .AddEndpointFilter<MembroAbitazioneFilter>();

        foreach (var modulo in services.GetServices<IModuloAbitazione>())
        {
            modulo.Map(abitazione);
        }

        return abitazione;
    }
}
