using System.Net;
using System.Net.Http.Json;
using AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;
using AnimeQuizTrainer.Application.DTOs.Auth;
using AnimeQuizTrainer.Infrastructure.Data;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AnimeQuizTrainer.Api.IntegrationTests;

/// <summary>Characterization of /api/auth (backend-refactor part 0). Error statuses are the CURRENT ones.</summary>
public class AuthEndpointsTests(PostgresFixture fixture) : ApiTestBase(fixture)
{
    private static RegisterRequest NewRegisterRequest(string name = "alice", string email = "alice@example.com") =>
        new(name, email, DefaultPassword);

    private static async Task<AuthResponse> ReadAuthAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<AuthResponse>())!;

    [DockerFact]
    public async Task Register_ValidRequest_Returns201WithTokensAndUser()
    {
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", NewRegisterRequest());

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await ReadAuthAsync(response);
        auth.AccessToken.Should().NotBeNullOrEmpty();
        auth.RefreshToken.Should().NotBeNullOrEmpty();
        auth.ExpiresAt.Should().BeAfter(DateTime.UtcNow);
        auth.User.Username.Should().Be("alice");
        auth.User.Email.Should().Be("alice@example.com");
        auth.User.IsAdmin.Should().BeFalse();
    }

    [DockerFact]
    public async Task Register_DuplicateEmail_Returns400()
    {
        // pinned: becomes 409 in part 3
        await RegisterAsync("alice", "alice@example.com");
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", NewRegisterRequest("bob", "alice@example.com"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [DockerFact]
    public async Task Register_DuplicateUsername_Returns400()
    {
        // pinned: becomes 409 in part 3
        await RegisterAsync("alice", "alice@example.com");
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", NewRegisterRequest("alice", "other@example.com"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [DockerTheory]
    [InlineData("ab", "a@example.com", "Passw0rd!")]
    [InlineData("alice", "not-an-email", "Passw0rd!")]
    [InlineData("alice", "a@example.com", "short")]
    public async Task Register_InvalidInput_Returns400(string username, string email, string password)
    {
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(username, email, password));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [DockerFact]
    public async Task Login_CorrectCredentials_Returns200WithTokens()
    {
        await RegisterAsync("alice", "alice@example.com");
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("alice@example.com", DefaultPassword));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await ReadAuthAsync(response);
        auth.AccessToken.Should().NotBeNullOrEmpty();
        auth.RefreshToken.Should().NotBeNullOrEmpty();
        auth.User.Email.Should().Be("alice@example.com");
    }

    [DockerFact]
    public async Task Login_WrongPassword_Returns401()
    {
        await RegisterAsync("alice", "alice@example.com");
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("alice@example.com", "wrong-password"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Login_UnknownEmail_Returns401()
    {
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@example.com", DefaultPassword));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Refresh_ActiveToken_ReturnsNewTokensAndRevokesOldOne()
    {
        var registered = await RegisterAsync();
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(registered.RefreshToken));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = await ReadAuthAsync(response);
        rotated.RefreshToken.Should().NotBe(registered.RefreshToken);
        rotated.AccessToken.Should().NotBeNullOrEmpty();

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var old = await db.RefreshTokens.SingleAsync(t => t.Token == registered.RefreshToken);
        old.RevokedAt.Should().NotBeNull();
        var current = await db.RefreshTokens.SingleAsync(t => t.Token == rotated.RefreshToken);
        current.RevokedAt.Should().BeNull();
    }

    [DockerFact]
    public async Task Refresh_ReusedToken_Returns401()
    {
        var registered = await RegisterAsync();
        using var client = CreateAnonymousClient();
        var first = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(registered.RefreshToken));
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(registered.RefreshToken));

        second.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Refresh_ExpiredToken_Returns401()
    {
        var registered = await RegisterAsync();
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var affected = await db.RefreshTokens.Where(t => t.Token == registered.RefreshToken)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddDays(-1)));
            affected.Should().Be(1, "the test must really expire the token it just issued");
        }
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(registered.RefreshToken));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Refresh_TokenRevokedInDb_Returns401()
    {
        var registered = await RegisterAsync();
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var affected = await db.RefreshTokens.Where(t => t.Token == registered.RefreshToken)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTime.UtcNow));
            affected.Should().Be(1, "the test must really revoke the token it just issued");
        }
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(registered.RefreshToken));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Register_ValidRequest_StoresBCryptHashNotPlainPassword()
    {
        var registered = await RegisterAsync("alice", "alice@example.com");

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == registered.User.Id);

        user.PasswordHash.Should().NotBe(DefaultPassword);
        BCrypt.Net.BCrypt.Verify(DefaultPassword, user.PasswordHash).Should().BeTrue();
    }

    [DockerFact]
    public async Task Refresh_UnknownToken_Returns401()
    {
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest("unknown-token"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Refresh_EmptyToken_Returns400()
    {
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(""));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [DockerFact]
    public async Task Logout_ActiveToken_Returns204AndTokenCanNoLongerRefresh()
    {
        var registered = await RegisterAsync();
        using var client = CreateAnonymousClient();

        var logout = await client.PostAsJsonAsync("/api/auth/logout", new RefreshTokenRequest(registered.RefreshToken));
        var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(registered.RefreshToken));

        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Logout_UnknownToken_Returns204()
    {
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/auth/logout", new RefreshTokenRequest("unknown-token"));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [DockerFact]
    public async Task Logout_SameTokenTwice_BothReturn204()
    {
        var registered = await RegisterAsync();
        using var client = CreateAnonymousClient();

        var first = await client.PostAsJsonAsync("/api/auth/logout", new RefreshTokenRequest(registered.RefreshToken));
        var second = await client.PostAsJsonAsync("/api/auth/logout", new RefreshTokenRequest(registered.RefreshToken));

        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
