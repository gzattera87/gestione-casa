using System.Net.Http.Headers;
using Casa.Api.Abitazioni;
using Casa.Api.Notifiche;
using Casa.Domain.Contesto;
using Casa.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Casa.Tests.Infrastruttura;

/// <summary>
/// API in memoria su PostgreSQL (Testcontainers), con validazione JWT su chiave di test
/// e un endpoint di prova sotto /api/v1/abitazioni/{abitazioneId}/prova.
/// </summary>
public sealed class CasaApiFactory(DatabaseFixture database, Action<IServiceCollection>? servizi = null)
    : WebApplicationFactory<Program>
{
    private static readonly SemaphoreSlim MigrazioneLock = new(1, 1);
    private static bool _migrato;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Casa", database.ConnectionString);
        builder.UseSetting("Firebase:ProjectId", TokenDiProva.ProjectId);
        builder.UseSetting("Notifiche:Modalita", "Finta");
        builder.UseSetting("Scheduler:Audience", TokenDiProva.AudienceScheduler);
        builder.UseSetting("Scheduler:ServiceAccount", TokenDiProva.ServiceAccountScheduler);

        builder.ConfigureTestServices(services =>
        {
            // Stessa chiave di prova per i due schemi: i test sul token Firebase verso l'endpoint
            // interno verificano davvero issuer e audience, non solo la firma.
            foreach (var schema in new[] { JwtBearerDefaults.AuthenticationScheme, NotificheExtensions.SchemaScheduler })
            {
                services.PostConfigure<JwtBearerOptions>(schema, options =>
                {
                    options.Authority = null;
                    options.ConfigurationManager = null;
                    options.Configuration = new OpenIdConnectConfiguration();
                    options.TokenValidationParameters.IssuerSigningKey = TokenDiProva.Chiave;
                });
            }

            services.AddSingleton<IModuloAbitazione, ModuloDiProva>();
            servizi?.Invoke(services);
        });
    }

    public async Task MigraAsync()
    {
        await MigrazioneLock.WaitAsync();
        try
        {
            if (_migrato) return;
            await using var scope = Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<CasaDbContext>().Database.MigrateAsync();
            _migrato = true;
        }
        finally
        {
            MigrazioneLock.Release();
        }
    }

    /// <summary>Le notifiche "inviate" dall'API (Notifiche:Modalita = Finta).</summary>
    public NotificatoreFinto Notifiche => Services.GetRequiredService<NotificatoreFinto>();

    public HttpClient ClientPer(string uid, string? nome = "Mario Rossi")
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TokenDiProva.Crea(uid, nome: nome));
        return client;
    }

    private sealed class ModuloDiProva : IModuloAbitazione
    {
        public void Map(RouteGroupBuilder abitazione) =>
            abitazione.MapGet("/prova", (IAbitazioneCorrente corrente) =>
                TypedResults.Ok(new { abitazioneId = corrente.Id, ruolo = corrente.Ruolo.ToString() }));
    }
}
