using Casa.Domain;
using Casa.Domain.Contesto;

namespace Casa.Api.Abitazioni;

/// <summary>
/// Policy "AmministratoreAbitazione": l'endpoint è riservato agli Amministratori
/// dell'abitazione corrente. Gira dopo <see cref="MembroAbitazioneFilter"/> (filtro del
/// gruppo), quindi un non membro ha già ricevuto 404; un Membro riceve 403.
/// </summary>
public sealed class AmministratoreAbitazioneFilter(IAbitazioneCorrente abitazioneCorrente) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (!abitazioneCorrente.Impostata || abitazioneCorrente.Ruolo != RuoloAbitazione.Amministratore)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Operazione riservata agli amministratori",
                detail: "Solo un Amministratore dell'abitazione può eseguire questa operazione.");
        }

        return await next(context);
    }
}

public static class AmministratoreAbitazioneExtensions
{
    /// <summary>Da applicare prima di <c>Valida&lt;T&gt;()</c>: un Membro riceve 403 senza validazione del body.</summary>
    public static RouteHandlerBuilder RichiedeAmministratore(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<AmministratoreAbitazioneFilter>();
}
