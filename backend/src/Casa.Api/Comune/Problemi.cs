using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Casa.Api.Comune;

/// <summary>Risposte di errore ProblemDetails (RFC 9457) usate dagli endpoint.</summary>
public static class Problemi
{
    public static ProblemHttpResult NonTrovato(string titolo) =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: titolo);

    public static ProblemHttpResult Conflitto(string dettaglio) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Operazione non consentita", detail: dettaglio);

    /// <summary>400 con l'errore associato a un campo della richiesta.</summary>
    public static ValidationProblem NonValido(string campo, string messaggio) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [messaggio] });

    /// <summary>Violazione di un indice UNIQUE (es. due richieste concorrenti con lo stesso nome).</summary>
    public static bool IsViolazioneUnicita(this DbUpdateException eccezione) =>
        eccezione.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
