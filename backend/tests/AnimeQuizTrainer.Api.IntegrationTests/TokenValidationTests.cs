using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;
using AwesomeAssertions;
using Microsoft.IdentityModel.Tokens;

namespace AnimeQuizTrainer.Api.IntegrationTests;

/// <summary>Access token validation on a protected endpoint. Each rejected token differs from the accepted one in one property.</summary>
public class TokenValidationTests(PostgresFixture fixture) : ApiTestBase(fixture)
{
    private const string ProtectedRoute = "/api/progress/summary";

    private async Task<HttpStatusCode> CallWithTokenAsync(
        string key = ApiFactory.SecretKey,
        string issuer = ApiFactory.Issuer,
        string audience = ApiFactory.Audience,
        int expiresInMinutes = 5,
        bool signed = true)
    {
        var auth = await RegisterAsync();
        var token = new JwtSecurityToken(
            issuer,
            audience,
            [new Claim(JwtRegisteredClaimNames.Sub, auth.User.Id.ToString())],
            notBefore: DateTime.UtcNow.AddHours(-1),
            expires: DateTime.UtcNow.AddMinutes(expiresInMinutes),
            signingCredentials: signed
                ? new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256)
                : null);

        using var client = CreateClientWithToken(new JwtSecurityTokenHandler().WriteToken(token));
        return (await client.GetAsync(ProtectedRoute)).StatusCode;
    }

    [DockerFact]
    public async Task ProtectedEndpoint_ValidHandMadeToken_Returns200() =>
        (await CallWithTokenAsync()).Should().Be(HttpStatusCode.OK);

    [DockerFact]
    public async Task ProtectedEndpoint_ExpiredToken_Returns401() =>
        (await CallWithTokenAsync(expiresInMinutes: -1)).Should().Be(HttpStatusCode.Unauthorized);

    [DockerFact]
    public async Task ProtectedEndpoint_WrongSigningKey_Returns401() =>
        (await CallWithTokenAsync(key: "another-secret-key-0123456789-abcdefghijkl")).Should().Be(HttpStatusCode.Unauthorized);

    [DockerFact]
    public async Task ProtectedEndpoint_UnsignedToken_Returns401() =>
        (await CallWithTokenAsync(signed: false)).Should().Be(HttpStatusCode.Unauthorized);

    [DockerFact]
    public async Task ProtectedEndpoint_WrongIssuer_Returns401() =>
        (await CallWithTokenAsync(issuer: "someone-else")).Should().Be(HttpStatusCode.Unauthorized);

    [DockerFact]
    public async Task ProtectedEndpoint_WrongAudience_Returns401() =>
        (await CallWithTokenAsync(audience: "someone-else")).Should().Be(HttpStatusCode.Unauthorized);
}
