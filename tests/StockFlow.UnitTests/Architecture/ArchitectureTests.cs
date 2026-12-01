using System.Reflection;
using NetArchTest.Rules;

namespace StockFlow.UnitTests.Architecture;

// Checks against StockFlow.Api only bite once the Api has types in StockFlow.Api.* namespaces
// (endpoints, DI extensions); today its only type is the global top-level Program. Until then,
// the project graph already blocks those dependencies, since they would be circular references.
public class ArchitectureTests
{
    private const string ApplicationNamespace = "StockFlow.Application";
    private const string InfrastructureNamespace = "StockFlow.Infrastructure";
    private const string ApiNamespace = "StockFlow.Api";
    private const string EntityFrameworkCoreNamespace = "Microsoft.EntityFrameworkCore";

    // global:: because StockFlow.UnitTests.Domain (test folder) would shadow StockFlow.Domain.
    private static readonly Assembly DomainAssembly = typeof(global::StockFlow.Domain.AssemblyMarker).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(global::StockFlow.Application.AssemblyMarker).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(global::StockFlow.Infrastructure.AssemblyMarker).Assembly;

    [Fact]
    public void Domain_ShouldNotDependOn_Application() =>
        AssertNoDependency(DomainAssembly, ApplicationNamespace);

    [Fact]
    public void Domain_ShouldNotDependOn_Infrastructure() =>
        AssertNoDependency(DomainAssembly, InfrastructureNamespace);

    [Fact]
    public void Domain_ShouldNotDependOn_Api() =>
        AssertNoDependency(DomainAssembly, ApiNamespace);

    [Fact]
    public void Domain_ShouldNotDependOn_EntityFrameworkCore() =>
        AssertNoDependency(DomainAssembly, EntityFrameworkCoreNamespace);

    [Fact]
    public void Application_ShouldNotDependOn_Infrastructure() =>
        AssertNoDependency(ApplicationAssembly, InfrastructureNamespace);

    [Fact]
    public void Application_ShouldNotDependOn_Api() =>
        AssertNoDependency(ApplicationAssembly, ApiNamespace);

    [Fact]
    public void Infrastructure_ShouldNotDependOn_Api() =>
        AssertNoDependency(InfrastructureAssembly, ApiNamespace);

    private static void AssertNoDependency(Assembly assembly, string forbiddenNamespace)
    {
        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOn(forbiddenNamespace)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"{assembly.GetName().Name} depends on {forbiddenNamespace}: " +
            string.Join(", ", result.FailingTypeNames ?? []));
    }
}
