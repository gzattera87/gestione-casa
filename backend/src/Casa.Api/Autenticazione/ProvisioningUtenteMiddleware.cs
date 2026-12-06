using Casa.Infrastructure.Contesto;

namespace Casa.Api.Autenticazione;

/// <summary>Dopo l'autenticazione, valorizza l'utente corrente creandolo se necessario.</summary>
public sealed class ProvisioningUtenteMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ProvisioningUtente provisioning, UtenteCorrente utenteCorrente)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var utenteId = await provisioning.AssicuraUtenteAsync(context.User, context.RequestAborted);
            utenteCorrente.Imposta(utenteId);
        }

        await next(context);
    }
}
