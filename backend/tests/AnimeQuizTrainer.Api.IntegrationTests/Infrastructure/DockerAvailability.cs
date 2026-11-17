using System.Diagnostics;

namespace AnimeQuizTrainer.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Detects whether a Docker engine is reachable (docker info exits with 0).
/// Without Docker integration tests are reported as Skipped (with a reason), never silently passed.
/// If REQUIRE_DOCKER is set to 1/true (CI), a missing Docker is a test FAILURE instead of a skip.
/// </summary>
public static class DockerAvailability
{
    public const string SkipReason =
        "Docker is not available (docker info failed): Testcontainers PostgreSQL cannot start. Start Docker and re-run.";

    public const string RequireDockerVariable = "REQUIRE_DOCKER";

    public const string RequiredFailureMessage =
        "REQUIRE_DOCKER is set, but Docker is not available (docker info failed): integration tests cannot run. " +
        "Start Docker, or unset REQUIRE_DOCKER to have these tests reported as Skipped.";

    private static readonly Lazy<bool> Detected = new(Detect);

    public static bool IsAvailable => Detected.Value;

    /// <summary>True when REQUIRE_DOCKER is set to anything except empty, "0" or "false" (case-insensitive), so a typo cannot silently re-enable skipping.</summary>
    public static bool IsRequired => IsRequiredValue(Environment.GetEnvironmentVariable(RequireDockerVariable));

    public static bool IsRequiredValue(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Trim() != "0"
        && !value.Trim().Equals("false", StringComparison.OrdinalIgnoreCase);

    /// <summary>The Skip reason to put on a test, or null when it must run (and fail if Docker is missing and required).</summary>
    public static string? GetSkipReason(bool dockerAvailable, bool dockerRequired) =>
        dockerAvailable || dockerRequired ? null : SkipReason;

    private static bool Detect()
    {
        try
        {
            var startInfo = new ProcessStartInfo("docker", "info")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(startInfo);
            if (process is null)
                return false;

            // Drain output so the process cannot block on a full pipe.
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit(TimeSpan.FromSeconds(20)))
            {
                process.Kill(entireProcessTree: true);
                return false;
            }

            return process.ExitCode == 0;
        }
        catch (Exception)
        {
            // Docker CLI is not installed or cannot be started.
            return false;
        }
    }
}
