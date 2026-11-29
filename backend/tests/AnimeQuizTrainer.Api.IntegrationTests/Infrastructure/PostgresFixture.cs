using Testcontainers.PostgreSql;

namespace AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;

/// <summary>
/// One PostgreSQL container and one API host per test assembly (collection fixture).
/// When Docker is unavailable nothing is started: tests are Skipped by DockerFact/DockerTheory,
/// or fail with a clear message if REQUIRE_DOCKER=1.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    private ApiFactory? _factory;

    public string ConnectionString =>
        _container?.GetConnectionString()
        ?? throw new InvalidOperationException("PostgreSQL container is not running (Docker unavailable).");

    /// <summary>The API host, created lazily on first use (tests of one collection run sequentially).</summary>
    public ApiFactory Factory => _factory ??= new ApiFactory(ConnectionString);

    public async Task InitializeAsync()
    {
        if (!DockerAvailability.IsAvailable)
        {
            // Without REQUIRE_DOCKER the tests are already Skipped; with it, fail loudly (fixture failure fails every test).
            if (DockerAvailability.IsRequired)
                throw new InvalidOperationException(DockerAvailability.RequiredFailureMessage);
            return;
        }

        _container = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await _container.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
        if (_container is not null)
            await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Api";
}
