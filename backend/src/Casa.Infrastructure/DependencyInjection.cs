using Casa.Domain.Contesto;
using Casa.Infrastructure.Contesto;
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

        return services;
    }
}
