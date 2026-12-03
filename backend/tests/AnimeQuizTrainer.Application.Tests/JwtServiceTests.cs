using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using AnimeQuizTrainer.Domain.Entities;
using AnimeQuizTrainer.Infrastructure.Services;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace AnimeQuizTrainer.Application.Tests;

/// <summary>
/// Characterization tests of JwtService (backend-refactor part 0): claims, expiry and refresh token shape
/// exactly as emitted today. No sleep: expiry is checked against a before/after window of UTC now.
/// </summary>
public class JwtServiceTests
{
    private const string SecretKey = "unit-test-secret-key-at-least-32-chars-long!";
    private const string Issuer = "TestIssuer";
    private const string Audience = "TestAudience";
    private const int AccessMinutes = 15;
    private const int RefreshDays = 7;

    private static Dictionary<string, string?> ValidSettings() => new()
    {
        ["Jwt:SecretKey"] = SecretKey,
        ["Jwt:Issuer"] = Issuer,
        ["Jwt:Audience"] = Audience,
        ["Jwt:AccessTokenExpirationMinutes"] = AccessMinutes.ToString(CultureInfo.InvariantCulture),
        ["Jwt:RefreshTokenExpirationDays"] = RefreshDays.ToString(CultureInfo.InvariantCulture)
    };

    private static JwtService CreateSut(Dictionary<string, string?>? settings = null)
    {
        var values = settings ?? ValidSettings();
        var config = Substitute.For<IConfiguration>();
        config[Arg.Any<string>()].Returns(call => values.GetValueOrDefault(call.Arg<string>()));
        return new JwtService(config);
    }

    private static User CreateUser(bool isAdmin = false) => new()
    {
        Id = Guid.NewGuid(),
        Username = "alice",
        Email = "alice@example.com",
        IsAdmin = isAdmin
    };

    private static JwtSecurityToken Read(string token) => new JwtSecurityTokenHandler().ReadJwtToken(token);

    [Fact]
    public void GenerateAccessToken_RegularUser_EmitsSubEmailUsernameAndIsAdminFalse()
    {
        var user = CreateUser(isAdmin: false);

        var (token, _) = CreateSut().GenerateAccessToken(user);

        var claims = Read(token).Claims.ToDictionary(c => c.Type, c => c.Value);
        claims[JwtRegisteredClaimNames.Sub].Should().Be(user.Id.ToString());
        claims[JwtRegisteredClaimNames.Email].Should().Be("alice@example.com");
        claims["username"].Should().Be("alice");
        claims["isAdmin"].Should().Be("false");
    }

    [Fact]
    public void GenerateAccessToken_AdminUser_EmitsIsAdminTrueLowercase()
    {
        var (token, _) = CreateSut().GenerateAccessToken(CreateUser(isAdmin: true));

        Read(token).Claims.Single(c => c.Type == "isAdmin").Value.Should().Be("true");
    }

    [Fact]
    public void GenerateAccessToken_CalledTwice_EmitsDifferentJti()
    {
        var sut = CreateSut();
        var user = CreateUser();

        var first = Read(sut.GenerateAccessToken(user).token).Id;
        var second = Read(sut.GenerateAccessToken(user).token).Id;

        first.Should().NotBeNullOrEmpty();
        first.Should().NotBe(second);
    }

    [Fact]
    public void GenerateAccessToken_Always_ExpiresAtIsNowPlusConfiguredMinutes()
    {
        var before = DateTime.UtcNow;

        var (token, expiresAt) = CreateSut().GenerateAccessToken(CreateUser());

        var after = DateTime.UtcNow;
        expiresAt.Should().BeOnOrAfter(before.AddMinutes(AccessMinutes)).And.BeOnOrBefore(after.AddMinutes(AccessMinutes));
        // JWT "exp" has second precision.
        Read(token).ValidTo.Should().BeCloseTo(expiresAt, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void GenerateAccessToken_Always_TokenValidatesWithSameKeyIssuerAndAudience()
    {
        var (token, _) = CreateSut().GenerateAccessToken(CreateUser());
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,
            ValidateAudience = true,
            ValidAudience = Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SecretKey)),
            ClockSkew = TimeSpan.Zero
        };

        var act = () => new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);

        act.Should().NotThrow();
    }

    [Fact]
    public void GenerateAccessToken_ValidatedWithOtherKey_Fails()
    {
        var (token, _) = CreateSut().GenerateAccessToken(CreateUser());
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("another-secret-key-at-least-32-chars-long!!"))
        };

        var act = () => new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);

        act.Should().Throw<SecurityTokenException>();
    }

    [Fact]
    public void GenerateRefreshToken_Always_IsBase64Of64Bytes()
    {
        var userId = Guid.NewGuid();

        var token = CreateSut().GenerateRefreshToken(userId);

        Convert.FromBase64String(token.Token).Should().HaveCount(64);
        token.UserId.Should().Be(userId);
        token.RevokedAt.Should().BeNull();
    }

    [Fact]
    public void GenerateRefreshToken_ManyCalls_AllTokensAreUnique()
    {
        var sut = CreateSut();

        var tokens = Enumerable.Range(0, 100).Select(_ => sut.GenerateRefreshToken(Guid.NewGuid()).Token).ToList();

        tokens.Distinct().Should().HaveCount(100);
    }

    [Fact]
    public void GenerateRefreshToken_Always_ExpiresAtIsNowPlusConfiguredDays()
    {
        var before = DateTime.UtcNow;

        var token = CreateSut().GenerateRefreshToken(Guid.NewGuid());

        var after = DateTime.UtcNow;
        token.ExpiresAt.Should().BeOnOrAfter(before.AddDays(RefreshDays)).And.BeOnOrBefore(after.AddDays(RefreshDays));
        token.IsActive.Should().BeTrue();
    }

    [Theory]
    [InlineData("Jwt:AccessTokenExpirationMinutes")]
    [InlineData("Jwt:RefreshTokenExpirationDays")]
    public void Constructor_MissingExpirationSetting_ThrowsArgumentNullException(string missingKey)
    {
        var settings = ValidSettings();
        settings.Remove(missingKey);

        var act = () => CreateSut(settings);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("Jwt:AccessTokenExpirationMinutes")]
    [InlineData("Jwt:RefreshTokenExpirationDays")]
    public void Constructor_NonNumericExpirationSetting_ThrowsFormatException(string key)
    {
        var settings = ValidSettings();
        settings[key] = "abc";

        var act = () => CreateSut(settings);

        act.Should().Throw<FormatException>();
    }

    // CURRENT behavior: a missing SecretKey is NOT detected in the constructor (null-forgiving read);
    // it only fails when a token is generated. Program.cs guards the key outside Development.
    [Fact]
    public void GenerateAccessToken_MissingSecretKey_ThrowsOnGenerationNotInConstructor()
    {
        var settings = ValidSettings();
        settings.Remove("Jwt:SecretKey");

        var sut = CreateSut(settings);
        var act = () => sut.GenerateAccessToken(CreateUser());

        act.Should().Throw<ArgumentNullException>();
    }
}
