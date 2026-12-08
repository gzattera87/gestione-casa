using Casa.Domain.Contesto;
using Casa.Infrastructure.Abitazioni;
using Casa.Infrastructure.Anagrafiche;
using Casa.Infrastructure.Contesto;
using Casa.Infrastructure.Ricorrenze;
using Casa.Infrastructure.Ripartizione;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Casa.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastruttura(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<AbitazioneCorrente>();
        services.AddScoped<IAbitazioneCorrente>(sp => sp.GetRequiredService<AbitazioneCorrente>());
        services.AddScoped<UtenteCorrente>();
        services.AddScoped<IUtenteCorrente>(sp => sp.GetRequiredService<UtenteCorrente>());

        services.AddDbContext<CasaDbContext>(options => options.UseNpgsql(connectionString));

        // Anagrafiche: dati iniziali di ogni nuova abitazione e verifica d'uso nei movimenti.
        services.AddScoped<IDatiInizialiAbitazione, DatiInizialiAnagrafiche>();
        services.AddScoped<IUsoAnagrafiche, UsoAnagraficheMovimenti>();

        services.AddScoped<CreazioneAbitazione>();
        services.AddScoped<IGeneratoreRicorrenze, GeneratoreRicorrenze>();
        services.AddScoped<RipartizioneMovimenti>();

        return services;
    }
}
