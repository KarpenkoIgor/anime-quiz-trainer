using System.Net.Http.Headers;
using System.Net.Http.Json;
using AnimeQuizTrainer.Application.DTOs.Auth;
using AnimeQuizTrainer.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;

/// <summary>Base class: clean database before every test plus auth helpers.</summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(PostgresFixture fixture) : IAsyncLifetime
{
    public const string DefaultPassword = "Passw0rd!";

    protected ApiFactory Factory => fixture.Factory;

    public Task InitializeAsync() => Factory.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected HttpClient CreateAnonymousClient() => Factory.CreateClient();

    protected async Task<AuthResponse> RegisterAsync(string? username = null, string? email = null, string password = DefaultPassword)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var request = new RegisterRequest(username ?? $"user{suffix}", email ?? $"user{suffix}@example.com", password);

        using var client = CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    /// <summary>Registers a regular (non-admin) user and returns a client carrying their access token.</summary>
    protected async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var auth = await RegisterAsync();
        return CreateClientWithToken(auth.AccessToken);
    }

    /// <summary>Registers a user, sets Users.IsAdmin directly in the database and logs in again so the token carries isAdmin=true.</summary>
    protected async Task<HttpClient> CreateAdminClientAsync()
    {
        var auth = await RegisterAsync();

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Users.Where(u => u.Id == auth.User.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsAdmin, true));
        }

        using var anonymous = CreateAnonymousClient();
        var login = await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.Email, DefaultPassword));
        login.EnsureSuccessStatusCode();
        var adminAuth = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        return CreateClientWithToken(adminAuth.AccessToken);
    }

    protected HttpClient CreateClientWithToken(string accessToken)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}
