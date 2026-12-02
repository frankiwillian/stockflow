using System.Reflection;
using NetArchTest.Rules;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;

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

    [Fact]
    public void EveryRequest_ShouldHaveExactlyOneHandler()
    {
        var requests = ConcreteApplicationTypes().Where(type => ClosedInterfaces(type, typeof(IRequest<>)).Any()).ToList();
        var handledRequests = ConcreteApplicationTypes()
            .SelectMany(type => ClosedInterfaces(type, typeof(IRequestHandler<,>)))
            .Select(contract => contract.GetGenericArguments()[0])
            .ToList();

        requests.ShouldNotBeEmpty();
        requests
            .Where(request => handledRequests.Count(handled => handled == request) != 1)
            .Select(request => request.Name)
            .ShouldBeEmpty();
    }

    [Fact]
    public void EveryRequest_ShouldBeEitherACommandOrAQuery()
    {
        ConcreteApplicationTypes()
            .Where(type => ClosedInterfaces(type, typeof(IRequest<>)).Any())
            .Where(type => ClosedInterfaces(type, typeof(ICommand<>)).Any() == ClosedInterfaces(type, typeof(IQuery<>)).Any())
            .Select(type => type.Name)
            .ShouldBeEmpty();
    }

    [Fact]
    public void QueryHandlers_ShouldNotDependOn_UnitOfWork()
    {
        var queryHandlers = ConcreteApplicationTypes().Where(type => ClosedInterfaces(type, typeof(IQueryHandler<,>)).Any()).ToList();

        queryHandlers.ShouldNotBeEmpty();
        queryHandlers
            .Where(handler => handler.GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Any(parameter => parameter.ParameterType == typeof(IUnitOfWork)))
            .Select(handler => handler.Name)
            .ShouldBeEmpty();
    }

    [Fact]
    public void Handlers_ShouldNotBePublic()
    {
        // The only way into a use case is ISender, so the pipeline (logging, validation) always runs.
        ConcreteApplicationTypes()
            .Where(type => ClosedInterfaces(type, typeof(IRequestHandler<,>)).Any() && type.IsPublic)
            .Select(type => type.Name)
            .ShouldBeEmpty();
    }

    private static IEnumerable<Type> ConcreteApplicationTypes() =>
        ApplicationAssembly.GetTypes().Where(type => type is { IsAbstract: false, IsInterface: false });

    private static IEnumerable<Type> ClosedInterfaces(Type type, Type openGeneric) =>
        type.GetInterfaces().Where(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == openGeneric);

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
