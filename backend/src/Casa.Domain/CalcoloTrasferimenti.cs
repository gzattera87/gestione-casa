namespace Casa.Domain;

/// <summary>Saldo netto di una persona: positivo se deve ricevere, negativo se deve dare.</summary>
public sealed record SaldoUtente(int UtenteId, decimal Saldo);

/// <summary>Pagamento suggerito da un debitore a un creditore.</summary>
public sealed record Trasferimento(int DaUtenteId, int AUtenteId, decimal Importo);

/// <summary>
/// Trasferimenti che pareggiano i saldi: il debitore con il saldo più negativo paga il
/// creditore con il saldo più positivo, fino a esaurimento. Ogni passo azzera almeno un saldo,
/// quindi i trasferimenti sono al più n−1 per n persone. A parità di saldo vince l'<c>UtenteId</c> minore.
/// </summary>
public static class CalcoloTrasferimenti
{
    public static IReadOnlyList<Trasferimento> Calcola(IEnumerable<SaldoUtente> saldi)
    {
        var elenco = saldi.ToList();
        if (elenco.Sum(s => s.Saldo) != 0)
        {
            throw new ArgumentException("La somma dei saldi deve essere zero.", nameof(saldi));
        }

        var residui = elenco.Where(s => s.Saldo != 0).ToDictionary(s => s.UtenteId, s => s.Saldo);
        var trasferimenti = new List<Trasferimento>();

        while (residui.Count > 0)
        {
            var debitore = residui.Where(r => r.Value < 0).OrderBy(r => r.Value).ThenBy(r => r.Key).First();
            var creditore = residui.Where(r => r.Value > 0).OrderByDescending(r => r.Value).ThenBy(r => r.Key).First();

            var importo = Math.Min(-debitore.Value, creditore.Value);
            trasferimenti.Add(new Trasferimento(debitore.Key, creditore.Key, importo));

            Aggiorna(residui, debitore.Key, debitore.Value + importo);
            Aggiorna(residui, creditore.Key, creditore.Value - importo);
        }

        return trasferimenti;
    }

    private static void Aggiorna(Dictionary<int, decimal> residui, int utenteId, decimal saldo)
    {
        if (saldo == 0)
        {
            residui.Remove(utenteId);
        }
        else
        {
            residui[utenteId] = saldo;
        }
    }
}
