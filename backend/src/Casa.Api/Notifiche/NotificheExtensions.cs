using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Casa.Api.Notifiche;

public static class NotificheExtensions
{
    public const string SchemaScheduler = "SchedulerOidc";
    public const string PoliticaScheduler = "Scheduler";
    public const string RottaEsecuzione = "/internal/promemoria/esegui";

    /// <summary>
    /// Notificatore push scelto da <c>Notifiche:Modalita</c>: <c>Fcm</c> (invio reale) o <c>Finta</c>
    /// (sviluppo e test). Obbligatoria, così un ambiente non configurato non "invia" in silenzio.
    /// </summary>
    public static IServiceCollection AddNotifiche(this IServiceCollection services, IConfiguration configuration, string firebaseProjectId)
    {
        var modalita = configuration["Notifiche:Modalita"];
        switch (modalita)
        {
            case "Fcm":
                services.AddSingleton<INotificatorePush>(sp =>
                    new NotificatoreFcm(firebaseProjectId, sp.GetRequiredService<ILogger<NotificatoreFcm>>()));
                break;
            case "Finta":
                services.AddSingleton<NotificatoreFinto>();
                services.AddSingleton<INotificatorePush>(sp => sp.GetRequiredService<NotificatoreFinto>());
                break;
            default:
                throw new InvalidOperationException(
                    "Configurare Notifiche:Modalita (variabile Notifiche__Modalita) con \"Fcm\" o \"Finta\".");
        }

        services.AddScoped<EsecuzionePromemoria>();
        return services;
    }

    /// <summary>
    /// Schema <see cref="SchemaScheduler"/>: accetta solo gli ID token OIDC emessi da Google per il service
    /// account di Cloud Scheduler (<c>Scheduler:ServiceAccount</c>) con audience <c>Scheduler:Audience</c>
    /// (l'URL del servizio). Senza configurazione ogni richiesta è rifiutata. Gli errori sono tutti 401.
    /// </summary>
    public static AuthenticationBuilder AddSchedulerOidc(this AuthenticationBuilder builder, IConfiguration configuration)
    {
        var audience = configuration["Scheduler:Audience"];
        var serviceAccount = configuration["Scheduler:ServiceAccount"];

        builder.AddJwtBearer(SchemaScheduler, options =>
        {
            options.Authority = "https://accounts.google.com";
            options.MapInboundClaims = false;
            options.TokenValidationParameters.ValidateIssuer = true;
            options.TokenValidationParameters.ValidIssuers = ["https://accounts.google.com", "accounts.google.com"];
            options.TokenValidationParameters.ValidateAudience = true;
            options.TokenValidationParameters.ValidAudience = string.IsNullOrWhiteSpace(audience) ? null : audience;
            options.TokenValidationParameters.ValidateLifetime = true;
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = context =>
                {
                    var email = context.Principal?.FindFirst("email")?.Value;
                    var verificata = context.Principal?.FindFirst("email_verified")?.Value;
                    if (string.IsNullOrWhiteSpace(serviceAccount)
                        || !string.Equals(email, serviceAccount, StringComparison.OrdinalIgnoreCase)
                        || !string.Equals(verificata, "true", StringComparison.OrdinalIgnoreCase))
                    {
                        context.Fail("Il token non è del service account dello scheduler.");
                    }
                    return Task.CompletedTask;
                },
            };
        });

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(PoliticaScheduler, new AuthorizationPolicyBuilder(SchemaScheduler)
                .RequireAuthenticatedUser()
                .Build());

        return builder;
    }

    /// <summary>Rotta interna chiamata ogni giorno da Cloud Scheduler, fuori da /api/v1.</summary>
    public static IEndpointRouteBuilder MapEsecuzionePromemoria(this IEndpointRouteBuilder app)
    {
        app.MapPost(RottaEsecuzione, async (EsecuzionePromemoria esecuzione, CancellationToken ct) =>
                TypedResults.Ok(await esecuzione.EseguiAsync(ct)))
            .RequireAuthorization(PoliticaScheduler)
            .WithName("EseguiPromemoria")
            .WithTags("Interno");
        return app;
    }
}
