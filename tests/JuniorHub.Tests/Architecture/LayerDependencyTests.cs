using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace JuniorHub.Tests.Architecture;

/// <summary>
/// Enforces the Clean Architecture dependency rule: dependencies point inwards only.
///
///   Api ──► Infrastructure ──► Application ──► Domain
///    └──────────────────────────►┘
///
/// Domain depends on nothing. Application depends only on Domain. Infrastructure implements
/// Application's interfaces. Api is the composition root and the only place that sees everything.
/// </summary>
public sealed class LayerDependencyTests
{
    private const string Domain = "JuniorHub.Domain";
    private const string Application = "JuniorHub.Application";
    private const string Infrastructure = "JuniorHub.Infrastructure";
    private const string Api = "JuniorHub.Api";

    private static readonly Assembly DomainAssembly = typeof(global::JuniorHub.Domain.AssemblyReference).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(global::JuniorHub.Application.AssemblyReference).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(global::JuniorHub.Infrastructure.AssemblyReference).Assembly;

    public static TheoryData<string, string[]> AllowedProjectReferences => new()
    {
        { Domain, [] },
        { Application, [Domain] },
        { Infrastructure, [Application] },
        { Api, [Application, Infrastructure] },
    };

    [Theory]
    [MemberData(nameof(AllowedProjectReferences))]
    public void Project_references_follow_the_dependency_rule(string project, string[] allowed)
    {
        var csproj = Path.Combine(SolutionRoot(), "src", project, $"{project}.csproj");
        var references = XDocument.Load(csproj).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')))
            .Order()
            .ToArray();

        Assert.Equal(allowed.Order(), references);
    }

    [Fact]
    public void Domain_has_no_package_references()
    {
        var csproj = Path.Combine(SolutionRoot(), "src", Domain, $"{Domain}.csproj");
        Assert.Empty(XDocument.Load(csproj).Descendants("PackageReference"));
    }

    [Fact]
    public void Domain_references_only_the_base_class_library()
    {
        var foreign = DomainAssembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => !name.StartsWith("System", StringComparison.Ordinal) && name is not ("netstandard" or "mscorlib"))
            .ToArray();

        Assert.Empty(foreign);
    }

    [Fact]
    public void Domain_does_not_depend_on_outer_layers_or_frameworks()
    {
        var result = Types.InAssembly(DomainAssembly).ShouldNot()
            .HaveDependencyOnAny(Application, Infrastructure, Api,
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Microsoft.Extensions")
            .GetResult();

        Assert.True(result.IsSuccessful, Failing(result));
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_api_or_frameworks()
    {
        var result = Types.InAssembly(ApplicationAssembly).ShouldNot()
            .HaveDependencyOnAny(Infrastructure, Api,
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "System.Net.Http")
            .GetResult();

        Assert.True(result.IsSuccessful, Failing(result));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_api()
    {
        var result = Types.InAssembly(InfrastructureAssembly).ShouldNot()
            .HaveDependencyOn(Api)
            .GetResult();

        Assert.True(result.IsSuccessful, Failing(result));
    }

    private static string Failing(TestResult result) =>
        "Breaks the dependency rule: " + string.Join(", ", result.FailingTypeNames ?? []);

    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "JuniorHub.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("JuniorHub.sln not found above the test output folder.");
    }
}
