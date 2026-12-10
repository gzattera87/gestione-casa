using System.Linq.Expressions;
using Casa.Domain;

namespace Casa.Infrastructure.Movimenti;

/// <summary>
/// Di chi è un'entrata, ricavato a ogni richiesta dal conto (o dal titolare) della sua modalità:
/// ogni membro vede le entrate sue e condivise, mai quelle personali degli altri.
/// Sono espressioni traducibili in SQL; non è un filtro globale perché saldi, ripartizione e
/// verifiche d'uso delle anagrafiche devono continuare a contare tutte le entrate.
/// </summary>
public static class VisibilitaEntrate
{
    /// <summary>
    /// Modalità su cui un'entrata è dell'utente o condivisa: conto comune o di cui è intestatario;
    /// senza conto, nessun titolare o titolare l'utente.
    /// </summary>
    public static Expression<Func<ModalitaPagamento, bool>> ModalitaPerEntrate(int utenteId) =>
        m => m.ContoId != null
            ? !m.Conto!.Intestatari.Any() || m.Conto.Intestatari.Any(i => i.UtenteId == utenteId)
            : m.TitolareUtenteId == null || m.TitolareUtenteId == utenteId;

    /// <summary>Movimento visibile all'utente: uscite, giroconti, rimborsi di bolletta ed entrate sue o condivise.</summary>
    public static Expression<Func<Movimento, bool>> Visibile(int utenteId)
    {
        Expression<Func<Movimento, bool>> sempreVisibile =
            m => m.Tipo != TipoMovimento.Entrata || m.Bolletta != null;
        Expression<Func<Movimento, ModalitaPagamento>> modalita = m => m.ModalitaPagamento;

        var suModalitaPropria = ModalitaPerEntrate(utenteId);
        var movimento = sempreVisibile.Parameters[0];
        var accesso = Sostituisci(modalita.Body, modalita.Parameters[0], movimento);
        return Expression.Lambda<Func<Movimento, bool>>(
            Expression.OrElse(
                sempreVisibile.Body,
                Sostituisci(suModalitaPropria.Body, suModalitaPropria.Parameters[0], accesso)),
            movimento);
    }

    /// <summary>Inserisce <paramref name="valore"/> al posto del parametro, per comporre espressioni traducibili.</summary>
    public static Expression Sostituisci(Expression corpo, ParameterExpression parametro, Expression valore) =>
        new SostituzioneParametro(parametro, valore).Visit(corpo);

    private sealed class SostituzioneParametro(ParameterExpression parametro, Expression valore) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == parametro ? valore : base.VisitParameter(node);
    }
}
