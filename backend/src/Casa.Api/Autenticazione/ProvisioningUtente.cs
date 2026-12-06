using System.Security.Claims;
using Casa.Domain;
using Casa.Infrastructure;
using Casa.Infrastructure.Contesto;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Npgsql;

namespace Casa.Api.Autenticazione;

/// <summary>
/// Trova o crea l'<see cref="Utente"/> che corrisponde al token Firebase. Al primo accesso,
/// in un'unica transazione, crea l'utente, l'abitazione "Casa mia", il membro Amministratore
/// e i dati iniziali dell'abitazione.
/// </summary>
public sealed class ProvisioningUtente(IServiceScopeFactory scopeFactory, IMemoryCache cache)
{
    private static readonly TimeSpan DurataCache = TimeSpan.FromMinutes(10);

    private sealed record UtenteInCache(int Id, string Email, string? NomeVisualizzato);

    public async Task<int> AssicuraUtenteAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var uid = principal.FindFirstValue("user_id")
            ?? principal.FindFirstValue("sub")
            ?? throw new InvalidOperationException("Token Firebase senza user_id.");
        var email = principal.FindFirstValue("email") ?? string.Empty;
        var nome = principal.FindFirstValue("name");

        var chiave = ("utente", uid);
        if (cache.TryGetValue(chiave, out UtenteInCache? inCache)
            && inCache!.Email == email
            && inCache.NomeVisualizzato == nome)
        {
            return inCache.Id;
        }

        // Scope separato: la transazione di provisioning imposta un'abitazione corrente
        // che non deve "trapelare" nella richiesta in corso.
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CasaDbContext>();

        var utente = await db.Utenti.SingleOrDefaultAsync(u => u.FirebaseUid == uid, cancellationToken);
        if (utente is null)
        {
            try
            {
                utente = await CreaUtenteAsync(scope.ServiceProvider, db, uid, email, nome, cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Due prime richieste concorrenti: l'altra ha già creato l'utente.
                db.ChangeTracker.Clear();
                utente = await db.Utenti.SingleAsync(u => u.FirebaseUid == uid, cancellationToken);
            }
        }
        else if (utente.Email != email || utente.NomeVisualizzato != nome)
        {
            utente.Email = email;
            utente.NomeVisualizzato = nome;
            await db.SaveChangesAsync(cancellationToken);
        }

        cache.Set(chiave, new UtenteInCache(utente.Id, utente.Email, utente.NomeVisualizzato), DurataCache);
        return utente.Id;
    }

    private static async Task<Utente> CreaUtenteAsync(
        IServiceProvider services,
        CasaDbContext db,
        string uid,
        string email,
        string? nome,
        CancellationToken cancellationToken)
    {
        await using var transazione = await db.Database.BeginTransactionAsync(cancellationToken);

        var utente = new Utente { FirebaseUid = uid, Email = email, NomeVisualizzato = nome };
        var abitazione = new Abitazione { Nome = Abitazione.NomePrimaAbitazione };
        db.MembriAbitazione.Add(new MembroAbitazione
        {
            Utente = utente,
            Abitazione = abitazione,
            Ruolo = RuoloAbitazione.Amministratore,
        });
        await db.SaveChangesAsync(cancellationToken);

        services.GetRequiredService<AbitazioneCorrente>().Imposta(abitazione.Id, RuoloAbitazione.Amministratore);
        foreach (var datiIniziali in services.GetServices<IDatiInizialiAbitazione>())
        {
            await datiIniziali.CreaAsync(db, abitazione, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);

        await transazione.CommitAsync(cancellationToken);
        return utente;
    }
}
