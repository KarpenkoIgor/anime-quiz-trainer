using AnimeQuizTrainer.Domain.Entities;
using AwesomeAssertions;

namespace AnimeQuizTrainer.Domain.Tests;

public class UserTests
{
    [Fact]
    public void NewUser_Defaults_IsNotAdminWithZeroQuizPosition()
    {
        var user = new User();

        user.IsAdmin.Should().BeFalse();
        user.QuizPosition.Should().Be(0);
    }
}
