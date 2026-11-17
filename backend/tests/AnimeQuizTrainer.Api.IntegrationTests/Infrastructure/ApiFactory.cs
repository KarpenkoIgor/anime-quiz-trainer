using AnimeQuizTrainer.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API against the Testcontainers database.
/// Program.cs reads configuration right after WebApplication.CreateBuilder, before ConfigureWebHost hooks run,
/// so settings are passed as environment variables (the same way production does it).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string SecretKey = "integration-tests-secret-key-0123456789-abcdef";
    public const string Issuer = "AnimeQuizTrainer.Tests";
    public const string Audience = "AnimeQuizTrainer.Tests";

    private readonly Dictionary<string, string?> _previousEnvironment = new();

    public ApiFactory(string connectionString)
    {
        SetEnvironment("ConnectionStrings__DefaultConnection", connectionString);
        SetEnvironment("Jwt__SecretKey", SecretKey);
        SetEnvironment("Jwt__Issuer", Issuer);
        SetEnvironment("Jwt__Audience", Audience);
        SetEnvironment("Jwt__AccessTokenExpirationMinutes", "60");
        SetEnvironment("Jwt__RefreshTokenExpirationDays", "7");
    }

    private void SetEnvironment(string name, string value)
    {
        _previousEnvironment[name] = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
            return;

        // Restore whatever the process had before this factory overrode it.
        foreach (var (name, previous) in _previousEnvironment)
            Environment.SetEnvironmentVariable(name, previous);
        _previousEnvironment.Clear();
    }

    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var tables = db.Model.GetEntityTypes()
            .Select(e => e.GetTableName())
            .Where(t => t is not null)
            .Distinct()
            .Select(t => $"\"{t}\"");

        // Table names come from the EF model, not from user input.
#pragma warning disable EF1002
        await db.Database.ExecuteSqlRawAsync($"TRUNCATE TABLE {string.Join(", ", tables)} RESTART IDENTITY CASCADE");
#pragma warning restore EF1002
    }
}
