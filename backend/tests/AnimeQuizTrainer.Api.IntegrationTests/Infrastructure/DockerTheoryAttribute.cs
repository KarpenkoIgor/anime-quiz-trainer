namespace AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;

/// <summary>[Theory] that is Skipped (with a reason) when Docker is unavailable; fails instead if REQUIRE_DOCKER is set.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DockerTheoryAttribute : TheoryAttribute
{
    public DockerTheoryAttribute()
    {
        Skip = DockerAvailability.GetSkipReason(DockerAvailability.IsAvailable, DockerAvailability.IsRequired);
    }
}
