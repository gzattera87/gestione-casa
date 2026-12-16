using System.Reflection;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Casa.Api.Abitazioni;
using Casa.Api.Anagrafiche;
using Casa.Api.Autenticazione;
using Casa.Api.Bollette;
using Casa.Api.Comune;
using Casa.Api.Dashboard;
using Casa.Api.DareAvere;
using Casa.Api.Importazioni;
using Casa.Api.ListaSpesa;
using Casa.Api.Movimenti;
using Casa.Api.Notifiche;
using Casa.Api.Profilo;
using Casa.Api.Ricorrenze;
using Casa.Api.Ripartizione;
using Casa.Api.Soglie;
using Casa.Api.Utenze;
using Casa.Infrastructure;
using FluentValidation;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Casa");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Configurare ConnectionStrings:Casa (variabile ConnectionStrings__Casa).");
}

var firebaseProjectId = builder.Configuration["Firebase:ProjectId"];
if (string.IsNullOrWhiteSpace(firebaseProjectId))
{
    throw new InvalidOperationException("Configurare Firebase:ProjectId (variabile Firebase__ProjectId).");
}

builder.Services.AddInfrastruttura(connectionString);
builder.Services.AddAutenticazioneFirebase(firebaseProjectId);
builder.Services.AddAuthentication().AddSchedulerOidc(builder.Configuration);
builder.Services.AddNotifiche(builder.Configuration, firebaseProjectId);
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ProvisioningUtente>();
builder.Services.AddSingleton<CacheAppartenenza>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
NomiCampi.UsaNomiJson();

builder.Services.AddScoped<GestioneMembri>();
builder.Services.AddScoped<IAvvisiSoglia, AvvisiSoglia>();

// Moduli di endpoint sotto /api/v1/abitazioni/{abitazioneId}.
builder.Services.AddSingleton<IModuloAbitazione, GestioneAbitazioniEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, MembriEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, InvitiEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, CategorieEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, ModalitaPagamentoEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, FornitoriEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, CategorieUtenzaEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, Casa.Api.Anagrafiche.ContiEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, MovimentiEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, UtenzeEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, BolletteEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, DashboardEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, RicorrenzeEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, ImpostazioniEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, Casa.Api.Ripartizione.ContiEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, RegolamentiEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, ImportazioneEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, PreferenzeNotificheEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, DareAvereEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, ListaSpesaEndpoints>();

// Importazione Excel: i file (max 1 MB) restano in memoria, senza file temporanei su disco.
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MemoryBufferThreshold = (int)ImportazioneEndpoints.LimiteRichiesta;
    options.MultipartBodyLengthLimit = ImportazioneEndpoints.LimiteRichiesta;
});

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Origini ammesse: Firebase Hosting del progetto + quelle configurate (localhost in sviluppo).
var originiCors = (builder.Configuration.GetSection("Cors:Origini").Get<string[]>() ?? [])
    .Append($"https://{firebaseProjectId}.web.app")
    .Append($"https://{firebaseProjectId}.firebaseapp.com")
    .ToArray();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(originiCors)
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Link d'invito: verso l'origine della richiesta se ammessa, altrimenti verso l'app pubblicata.
var urlApp = builder.Configuration["App:Url"];
builder.Services.AddSingleton(new LinkInviti(
    originiCors,
    string.IsNullOrWhiteSpace(urlApp) ? $"https://{firebaseProjectId}.web.app" : urlApp));

// Rate limiting sulle rotte /api/v1/inviti/{codice}: scoraggia i tentativi di indovinare i codici.
var richiesteInviti = builder.Configuration.GetValue("RateLimiting:Inviti:RichiesteAlMinuto", 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(InvitiEndpoints.PoliticaRateLimiting, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst("user_id")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "anonimo",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = richiesteInviti,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseMiddleware<ProvisioningUtenteMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

// Ambiente del database (dev, locale, produzione): il frontend lo mostra quando non è produzione.
var ambiente = builder.Configuration["App:Ambiente"];
if (string.IsNullOrWhiteSpace(ambiente))
{
    ambiente = "produzione";
}

// Versione completa dell'immagine in esecuzione (es. 1.0.0+45.abc1234), da Directory.Build.props.
var versione = typeof(Program).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

app.MapGet("/health", () => TypedResults.Ok(new { status = "ok", ambiente, versione }))
    .AllowAnonymous()
    .WithName("Health");

var v1 = app.MapGroup("/api/v1").RequireAuthorization();
v1.MapMe();
v1.MapDispositivi();
GestioneAbitazioniEndpoints.MapCreaAbitazione(v1);
InvitiEndpoints.MapInvitiPubblici(v1);
v1.MapAbitazione(app.Services);

// Esecuzione giornaliera dei promemoria: solo Cloud Scheduler (OIDC), mai i token degli utenti.
app.MapEsecuzionePromemoria();

app.Run();

public partial class Program;
