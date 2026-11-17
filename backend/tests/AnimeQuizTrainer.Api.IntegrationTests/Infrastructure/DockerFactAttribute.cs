namespace AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;

/// <summary>[Fact] that is Skipped (with a reason) when Docker is unavailable; fails instead if REQUIRE_DOCKER is set.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        Skip = DockerAvailability.GetSkipReason(DockerAvailability.IsAvailable, DockerAvailability.IsRequired);
    }
}
