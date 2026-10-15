using System.Reflection;
using JuniorHub.Domain.Common;

namespace JuniorHub.Tests.Architecture;

public sealed class DomainConventionTests
{
    private static readonly Type[] EntityTypes = typeof(global::JuniorHub.Domain.AssemblyReference).Assembly.GetTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsSubclassOf(typeof(Entity)))
        .ToArray();

    [Fact]
    public void Entities_live_in_a_module_namespace()
    {
        var outsideModules = EntityTypes
            .Where(t => t.Namespace is null or "JuniorHub.Domain" or "JuniorHub.Domain.Common" or "JuniorHub.Domain.Enums")
            .Select(t => t.Name);

        Assert.Empty(outsideModules);
    }

    [Fact]
    public void Entities_are_sealed()
    {
        Assert.Empty(EntityTypes.Where(t => !t.IsSealed).Select(t => t.Name));
    }

    [Fact]
    public void Entities_have_a_parameterless_constructor_for_persistence()
    {
        var missing = EntityTypes
            .Where(t => t.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) is null)
            .Select(t => t.Name);

        Assert.Empty(missing);
    }
}
