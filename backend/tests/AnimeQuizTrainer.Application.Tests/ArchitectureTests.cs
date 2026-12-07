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
    private static IEnumerable<Type> ServiceContracts() => ApplicationAssembly.GetExportedTypes()
        .Where(t => t.IsInterface && t.Namespace == typeof(IQuizService).Namespace && t != typeof(IAuthService));

    private static IEnumerable<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!);

    [Fact]
    public void Domain_References_NoOtherLayerOrFramework() =>
        References(DomainAssembly).Should().OnlyContain(name => name.StartsWith("System.", StringComparison.Ordinal));

    [Fact]
    public void Application_References_NoOuterLayerOrInfrastructureLibrary()
    {
        string[] forbidden =
        [
            "AnimeQuizTrainer.Infrastructure",
            "AnimeQuizTrainer.API",
            "Microsoft.AspNetCore",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.Extensions.Configuration",
            "Npgsql",
            "BCrypt",
            "Microsoft.IdentityModel",
            "System.IdentityModel"
        ];

        References(ApplicationAssembly).Should().NotContain(
            name => forbidden.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));
    }

    [Fact]
    public void AddApplication_Registers_EveryServiceFromApplication()
    {
        var services = new ServiceCollection().AddApplication();

        ServiceContracts().Should().NotBeEmpty().And.OnlyContain(contract => services.Any(d =>
            d.ServiceType == contract
            && d.Lifetime == ServiceLifetime.Scoped
            && d.ImplementationType!.Assembly == ApplicationAssembly));
    }
}
