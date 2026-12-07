using FluentValidation;

namespace Casa.Api.Comune;

public static class RegoleComuni
{
    /// <summary>Nome di un'icona Ionicons (es. "cart", "ellipsis-horizontal"), opzionale.</summary>
    public static IRuleBuilderOptions<T, string?> NomeIcona<T>(this IRuleBuilder<T, string?> regola, int lunghezzaMassima) =>
        regola
            .MaximumLength(lunghezzaMassima)
            .Matches("^[a-z0-9]+(-[a-z0-9]+)*$").WithMessage("Nome icona non valido.");
}
