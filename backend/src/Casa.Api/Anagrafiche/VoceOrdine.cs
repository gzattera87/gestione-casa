using FluentValidation;

namespace Casa.Api.Anagrafiche;

/// <summary>Elemento del body di riordino: <c>[{ "id": 3, "ordine": 0 }, ...]</c>.</summary>
public sealed record VoceOrdine(int Id, short Ordine);

public sealed class RiordinoValidator : AbstractValidator<List<VoceOrdine>>
{
    public RiordinoValidator()
    {
        RuleFor(v => v).NotEmpty().WithMessage("Indicare almeno un elemento.");
        RuleFor(v => v)
            .Must(v => v.Select(x => x.Id).Distinct().Count() == v.Count)
            .WithMessage("Ogni elemento può comparire una sola volta.");
        RuleForEach(v => v).ChildRules(voce => voce.RuleFor(x => x.Ordine).GreaterThanOrEqualTo((short)0));
    }
}
