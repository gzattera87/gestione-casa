using Testcontainers.PostgreSql;

namespace Casa.Tests.Infrastruttura;

/// <summary>Un container PostgreSQL condiviso da tutti i test della collection.</summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("casa")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>Connection string verso un altro database dello stesso server.</summary>
    public string ConnectionStringPer(string database) =>
        new Npgsql.NpgsqlConnectionStringBuilder(ConnectionString) { Database = database }.ConnectionString;

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Nome)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Nome = "Database";
}
