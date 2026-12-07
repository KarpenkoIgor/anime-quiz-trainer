using System.Reflection;
using AnimeQuizTrainer.Application.Extensions;
using AnimeQuizTrainer.Application.Services;
using AnimeQuizTrainer.Domain.Entities;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AnimeQuizTrainer.Application.Tests;

/// <summary>Guards the dependency direction API → Infrastructure → Application → Domain.</summary>
public class ArchitectureTests
{
    private static readonly Assembly ApplicationAssembly = typeof(IQuizService).Assembly;
    private static readonly Assembly DomainAssembly = typeof(Song).Assembly;

    // IAuthService is still implemented in Infrastructure; it moves in part 2 of docs/specs/backend-refactor.md.
    // Sub-namespaces count too, so moving a contract into a subfolder does not drop it from the check.
    private static IEnumerable<Type> ServiceContracts() => ApplicationAssembly.GetExportedTypes()
        .Where(t => t.IsInterface
            && $"{t.Namespace}.".StartsWith($"{typeof(IQuizService).Namespace}.", StringComparison.Ordinal)
            && t != typeof(IAuthService));

    private static IEnumerable<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!);

    // System.IdentityModel.* is a JWT library despite its prefix.
    private static bool IsBaseLibrary(string name) =>
        name.StartsWith("System.", StringComparison.Ordinal)
        && !name.StartsWith("System.IdentityModel", StringComparison.Ordinal);

    [Fact]
    public void Domain_References_OnlyTheBaseLibrary() =>
        References(DomainAssembly).Should().OnlyContain(name => IsBaseLibrary(name));

    // An allow list: a new dependency of Application has to be added here on purpose.
    [Fact]
    public void Application_References_OnlyDomainAndAbstractions()
    {
        string[] allowed =
        [
            "AnimeQuizTrainer.Domain",
            "Microsoft.Extensions.DependencyInjection.Abstractions"
        ];

        References(ApplicationAssembly).Should().OnlyContain(
            name => IsBaseLibrary(name) || allowed.Contains(name));
    }

    [Fact]
    public void AddApplication_Registers_EveryServiceFromApplication()
    {
        var services = new ServiceCollection().AddApplication();

        ServiceContracts().Should().NotBeEmpty().And.OnlyContain(contract => services.Any(d =>
            d.ServiceType == contract
            && d.Lifetime == ServiceLifetime.Scoped
            && d.ImplementationType != null
            && d.ImplementationType.Assembly == ApplicationAssembly));
    }
}
