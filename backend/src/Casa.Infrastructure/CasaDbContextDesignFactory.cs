using Casa.Infrastructure.Contesto;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Casa.Infrastructure;

/// <summary>
/// Usata solo dagli strumenti EF (migrations, bundle). La connection string si passa
/// con la variabile d'ambiente ConnectionStrings__Casa o con --connection.
/// </summary>
public sealed class CasaDbContextDesignFactory : IDesignTimeDbContextFactory<CasaDbContext>
{
    public CasaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Casa")
            ?? "Host=localhost;Database=casa;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<CasaDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new CasaDbContext(options, new AbitazioneCorrente(), TimeProvider.System);
    }
}
