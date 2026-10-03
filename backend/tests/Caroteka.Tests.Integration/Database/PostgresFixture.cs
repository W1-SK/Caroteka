using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Tests.Integration.Infrastructure;
using DotNet.Testcontainers.Builders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Respawn;
using Respawn.Graph;
using Testcontainers.PostgreSql;

namespace Caroteka.Tests.Integration.Database;

public sealed class PostgresFixture : IAsyncLifetime
{
    // Pinned to a minor release for reproducible runs; keep in sync with the deployment image.
    public const string Image = "postgres:17.12-alpine";

    private PostgreSqlContainer? _container;
    private Respawner? _respawner;

    public string ConnectionString => _container?.GetConnectionString()
        ?? throw new InvalidOperationException("The PostgreSQL container has not been started.");

    public static RespawnerOptions RespawnOptions => new()
    {
        DbAdapter = DbAdapter.Postgres,
        SchemasToInclude = ["public"],
        TablesToIgnore = [new Table("__EFMigrationsHistory")],
    };

    public async ValueTask InitializeAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        try
        {
            // Build() already probes the Docker endpoint, so it has to be inside the try as well.
            _container = new PostgreSqlBuilder(Image).Build();
            await _container.StartAsync(cancellationToken);
        }
        catch (DockerUnavailableException exception)
        {
            throw new InvalidOperationException(
                "Integration tests need a running Docker daemon for the PostgreSQL Testcontainer. Start Docker and run the tests again.",
                exception);
        }

        await using var factory = CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync(cancellationToken);
    }

    public CarotekaApiFactory CreateFactory() =>
        new CarotekaApiFactory().WithSetting("ConnectionStrings:Default", ConnectionString);

    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);

        _respawner ??= await Respawner.CreateAsync(connection, RespawnOptions);
        await _respawner.ResetAsync(connection);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollectionDefinition : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Database";
}

[Collection(DatabaseCollectionDefinition.Name)]
public abstract class DatabaseTest(PostgresFixture database) : IAsyncLifetime
{
    protected PostgresFixture Database { get; } = database;

    public virtual async ValueTask InitializeAsync() => await Database.ResetAsync(TestContext.Current.CancellationToken);

    public virtual ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
