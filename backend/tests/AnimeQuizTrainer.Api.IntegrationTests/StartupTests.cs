using AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;
using AnimeQuizTrainer.Application.Services;
using AnimeQuizTrainer.Infrastructure.Data;
using AnimeQuizTrainer.Infrastructure.Services;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnimeQuizTrainer.Api.IntegrationTests;

public class StartupTests(PostgresFixture fixture) : ApiTestBase(fixture)
{
    [DockerFact]
    public void Host_Starts_AndResolvesCoreServices()
    {
        using var scope = Factory.Services.CreateScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<AppDbContext>().Should().NotBeNull();
        sp.GetRequiredService<JwtService>().Should().NotBeNull();
        sp.GetRequiredService<IAuthService>().Should().NotBeNull();
        sp.GetRequiredService<IQuizService>().Should().NotBeNull();
        sp.GetRequiredService<IProgressService>().Should().NotBeNull();
        sp.GetRequiredService<IAnimeService>().Should().NotBeNull();
        sp.GetRequiredService<ISongService>().Should().NotBeNull();
    }

    [DockerFact]
    public async Task Host_Starts_AppliesAllMigrations()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var pending = await db.Database.GetPendingMigrationsAsync();
        var applied = await db.Database.GetAppliedMigrationsAsync();

        pending.Should().BeEmpty();
        applied.Should().NotBeEmpty();
    }
}
