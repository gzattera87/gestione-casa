using Casa.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Casa.Tests.Infrastruttura;

[Collection(DatabaseCollection.Nome)]
public abstract class ApiTestBase(DatabaseFixture database) : IAsyncLifetime
{
    protected CasaApiFactory Factory { get; } = new(database);

    public Task InitializeAsync() => Factory.MigraAsync();

    public async Task DisposeAsync() => await Factory.DisposeAsync();

    /// <summary>Esegue un'azione su un DbContext nuovo, fuori dalle richieste HTTP.</summary>
    protected async Task<T> ConDbAsync<T>(Func<CasaDbContext, Task<T>> azione)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await azione(scope.ServiceProvider.GetRequiredService<CasaDbContext>());
    }
}
