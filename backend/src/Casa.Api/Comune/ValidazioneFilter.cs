using FluentValidation;

namespace Casa.Api.Comune;

/// <summary>
/// Valida con FluentValidation l'argomento di tipo <typeparamref name="T"/> dell'endpoint.
/// Errori → 400 ValidationProblem. Gira dopo i filtri del gruppo: l'abitazione corrente è già impostata.
/// </summary>
public sealed class ValidazioneFilter<T>(IValidator<T> validatore) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var argomento = context.Arguments.OfType<T>().FirstOrDefault();
        if (argomento is null)
        {
            return Problemi.NonValido("body", "Corpo della richiesta mancante.");
        }

        var esito = await validatore.ValidateAsync(argomento, context.HttpContext.RequestAborted);
        if (!esito.IsValid)
        {
            return TypedResults.ValidationProblem(esito.ToDictionary());
        }

        return await next(context);
    }
}

public static class ValidazioneExtensions
{
    public static RouteHandlerBuilder Valida<T>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidazioneFilter<T>>();
}

public static class NomiCampi
{
    /// <summary>
    /// Nei ValidationProblem i campi hanno il nome JSON (camelCase), es. "importo", "categoriaId".
    /// I percorsi annidati ("voci[0].Ordine") sono convertiti segmento per segmento.
    /// </summary>
    public static void UsaNomiJson() =>
        ValidatorOptions.Global.PropertyNameResolver = (_, membro, _) =>
            membro is null ? null : System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(membro.Name);
}
