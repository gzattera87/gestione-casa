using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Casa.Api.Autenticazione;

public static class FirebaseAuthExtensions
{
    /// <summary>
    /// Valida gli ID token di Firebase come JWT Bearer standard e rende
    /// "utente autenticato" la policy di default e di fallback.
    /// </summary>
    public static IServiceCollection AddAutenticazioneFirebase(this IServiceCollection services, string projectId)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = $"https://securetoken.google.com/{projectId}";
                // Mantiene i nomi dei claim Firebase (user_id, email, name) senza rimapparli.
                options.MapInboundClaims = false;
                options.TokenValidationParameters.ValidateIssuer = true;
                options.TokenValidationParameters.ValidIssuer = $"https://securetoken.google.com/{projectId}";
                options.TokenValidationParameters.ValidateAudience = true;
                options.TokenValidationParameters.ValidAudience = projectId;
                options.TokenValidationParameters.ValidateLifetime = true;
            });

        var utenteAutenticato = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(utenteAutenticato)
            .SetFallbackPolicy(utenteAutenticato);

        return services;
    }
}
