namespace Casa.Domain;

/// <summary>Parte dell'importo di un'uscita a carico di un membro.</summary>
public sealed record QuotaUtente(int UtenteId, decimal Importo);

/// <summary>Peso di un membro nella divisione predefinita delle spese.</summary>
public sealed record PesoUtente(int UtenteId, int Peso);

/// <summary>
/// Calcolo delle quote di un'uscita ripartita. Le quote sono al centesimo e la loro somma è
/// sempre uguale all'importo.
/// </summary>
public static class CalcoloQuote
{
    /// <summary>
    /// Divisione in proporzione ai pesi (solo quelli maggiori di zero): ogni quota è arrotondata
    /// per difetto al centesimo e i centesimi residui vanno uno a uno ai resti maggiori, a parità
    /// all'<c>UtenteId</c> minore. 100 € su 1/1/1 → 33,34 + 33,33 + 33,33.
    /// </summary>
    public static IReadOnlyList<QuotaUtente> InParti(decimal importo, IEnumerable<PesoUtente> pesi)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(importo);

        var positivi = pesi.Where(p => p.Peso > 0).OrderBy(p => p.UtenteId).ToList();
        if (positivi.Count == 0)
        {
            throw new ArgumentException("Serve almeno un peso maggiore di zero.", nameof(pesi));
        }
        if (positivi.Select(p => p.UtenteId).Distinct().Count() != positivi.Count)
        {
            throw new ArgumentException("Un membro compare più volte.", nameof(pesi));
        }

        var centesimi = Centesimi(importo);
        long sommaPesi = positivi.Sum(p => (long)p.Peso);

        var parti = positivi
            .Select(p =>
            {
                var esatto = centesimi * p.Peso;
                return (p.UtenteId, Base: esatto / sommaPesi, Resto: esatto % sommaPesi);
            })
            .ToList();

        var residui = centesimi - parti.Sum(p => p.Base);
        var conCentesimo = parti
            .OrderByDescending(p => p.Resto)
            .ThenBy(p => p.UtenteId)
            .Take((int)residui)
            .Select(p => p.UtenteId)
            .ToHashSet();

        return parti
            .Select(p => new QuotaUtente(p.UtenteId, (p.Base + (conCentesimo.Contains(p.UtenteId) ? 1 : 0)) / 100m))
            .ToList();
    }

    /// <summary>Spesa personale: un'unica quota, del pagatore, pari all'importo (non genera debiti).</summary>
    public static IReadOnlyList<QuotaUtente> Personale(decimal importo, int pagatoreId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(importo);
        return [new QuotaUtente(pagatoreId, importo)];
    }

    /// <summary>
    /// Quote personalizzate: valide se nessuna è negativa o oltre il centesimo, i membri non si
    /// ripetono e la somma è uguale all'importo. Restituisce il messaggio d'errore, o null.
    /// </summary>
    public static string? VerificaPersonalizzate(decimal importo, IReadOnlyCollection<QuotaUtente> quote)
    {
        if (quote.Count == 0)
        {
            return "Indicare almeno una quota.";
        }
        if (quote.Any(q => q.Importo < 0 || decimal.Round(q.Importo, 2) != q.Importo))
        {
            return "Le quote devono essere positive o zero, al centesimo.";
        }
        if (quote.Select(q => q.UtenteId).Distinct().Count() != quote.Count)
        {
            return "Un membro compare più volte nelle quote.";
        }

        var somma = quote.Sum(q => q.Importo);
        return somma == importo
            ? null
            : $"La somma delle quote ({somma:0.00}) deve essere uguale all'importo ({importo:0.00}).";
    }

    private static long Centesimi(decimal importo)
    {
        var centesimi = importo * 100m;
        if (decimal.Truncate(centesimi) != centesimi)
        {
            throw new ArgumentException("L'importo deve essere al centesimo.", nameof(importo));
        }
        return (long)centesimi;
    }
}
