using System.Text.Json.Serialization;
using Casa.Api.Abitazioni;
using Casa.Api.Anagrafiche;
using Casa.Api.Autenticazione;
using Casa.Api.Bollette;
using Casa.Api.Comune;
using Casa.Api.Movimenti;
using Casa.Api.Profilo;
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
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ProvisioningUtente>();
builder.Services.AddSingleton<CacheAppartenenza>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
NomiCampi.UsaNomiJson();

// Moduli di endpoint sotto /api/v1/abitazioni/{abitazioneId}.
builder.Services.AddSingleton<IModuloAbitazione, CategorieEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, ModalitaPagamentoEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, MovimentiEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, SaldiEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, UtenzeEndpoints>();
builder.Services.AddSingleton<IModuloAbitazione, BolletteEndpoints>();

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

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseMiddleware<ProvisioningUtenteMiddleware>();
app.UseAuthorization();

app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" }))
    .AllowAnonymous()
    .WithName("Health");

var v1 = app.MapGroup("/api/v1").RequireAuthorization();
v1.MapMe();
v1.MapAbitazione(app.Services);

app.Run();

public partial class Program;
