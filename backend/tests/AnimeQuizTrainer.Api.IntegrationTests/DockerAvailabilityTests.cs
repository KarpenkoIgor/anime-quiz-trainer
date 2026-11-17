using AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;
using AwesomeAssertions;

namespace AnimeQuizTrainer.Api.IntegrationTests;

/// <summary>Pure logic of the Docker gate: Skip vs fail (REQUIRE_DOCKER). Does not need Docker.</summary>
public class DockerAvailabilityTests
{
    [Theory]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData(" 1 ", true)]
    [InlineData("yes", true)]
    [InlineData("on", true)]
    [InlineData("tru", true)]
    [InlineData(" False ", false)]
    [InlineData("   ", false)]
    [InlineData("0", false)]
    [InlineData("false", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsRequiredValue_Variable_ParsedAsExpected(string? value, bool expected)
    {
        DockerAvailability.IsRequiredValue(value).Should().Be(expected);
    }

    [Fact]
    public void GetSkipReason_DockerMissingAndNotRequired_ReturnsSkipReason()
    {
        DockerAvailability.GetSkipReason(dockerAvailable: false, dockerRequired: false)
            .Should().Be(DockerAvailability.SkipReason);
    }

    [Fact]
    public void GetSkipReason_DockerMissingButRequired_ReturnsNullSoTestRunsAndFails()
    {
        DockerAvailability.GetSkipReason(dockerAvailable: false, dockerRequired: true).Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetSkipReason_DockerAvailable_ReturnsNull(bool required)
    {
        DockerAvailability.GetSkipReason(dockerAvailable: true, dockerRequired: required).Should().BeNull();
    }
}
