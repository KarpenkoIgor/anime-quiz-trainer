using AnimeQuizTrainer.Domain.Entities;
using AwesomeAssertions;

namespace AnimeQuizTrainer.Domain.Tests;

public class RefreshTokenTests
{
    [Fact]
    public void IsActive_NotRevokedAndNotExpired_ReturnsTrue()
    {
        var token = new RefreshToken { ExpiresAt = DateTime.UtcNow.AddHours(2), RevokedAt = null };

        token.IsActive.Should().BeTrue();
    }

    [Fact]
    public void IsActive_Expired_ReturnsFalse()
    {
        var token = new RefreshToken { ExpiresAt = DateTime.UtcNow.AddHours(-2), RevokedAt = null };

        token.IsActive.Should().BeFalse();
    }

    [Fact]
    public void IsActive_RevokedButNotExpired_ReturnsFalse()
    {
        var token = new RefreshToken
        {
            ExpiresAt = DateTime.UtcNow.AddHours(2),
            RevokedAt = DateTime.UtcNow.AddHours(-1)
        };

        token.IsActive.Should().BeFalse();
    }

    [Fact]
    public void IsActive_RevokedAndExpired_ReturnsFalse()
    {
        var token = new RefreshToken
        {
            ExpiresAt = DateTime.UtcNow.AddHours(-2),
            RevokedAt = DateTime.UtcNow.AddHours(-3)
        };

        token.IsActive.Should().BeFalse();
    }
}
