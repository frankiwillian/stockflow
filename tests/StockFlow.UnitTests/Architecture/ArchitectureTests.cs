using System.Reflection;
using System.Runtime.CompilerServices;
using FluentValidation;
using NetArchTest.Rules;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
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
    private const string DapperNamespace = "Dapper";
    private const string RabbitMqNamespace = "RabbitMQ.Client";
    private const string HangfireNamespace = "Hangfire";
    private const string RedisNamespace = "StackExchange.Redis";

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
    public void Domain_ShouldNotDependOn_Dapper() =>
        AssertNoDependency(DomainAssembly, DapperNamespace);

    [Fact]
    public void Application_ShouldNotDependOn_Dapper() =>
        AssertNoDependency(ApplicationAssembly, DapperNamespace);

    [Fact]
    public void Domain_ShouldNotDependOn_RabbitMq() =>
        AssertNoDependency(DomainAssembly, RabbitMqNamespace);

    [Fact]
    public void Application_ShouldNotDependOn_RabbitMq() =>
        AssertNoDependency(ApplicationAssembly, RabbitMqNamespace);

    [Fact]
    public void Domain_ShouldNotDependOn_Hangfire() =>
        AssertNoDependency(DomainAssembly, HangfireNamespace);

    [Fact]
    public void Application_ShouldNotDependOn_Hangfire() =>
        AssertNoDependency(ApplicationAssembly, HangfireNamespace);

    [Fact]
    public void Application_ShouldNotDependOn_Redis() =>
        AssertNoDependency(ApplicationAssembly, RedisNamespace);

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
    public void QueryHandlers_ShouldNotDependOn_UnitOfWorkOrOutbox()
    {
        var queryHandlers = ConcreteApplicationTypes().Where(type => ClosedInterfaces(type, typeof(IQueryHandler<,>)).Any()).ToList();

        queryHandlers.ShouldNotBeEmpty();
        queryHandlers
            .Where(handler => handler.GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Any(parameter => parameter.ParameterType == typeof(IUnitOfWork) || parameter.ParameterType == typeof(IEventOutbox)))
            .Select(handler => handler.Name)
            .ShouldBeEmpty();
    }

    [Fact]
    public void Handlers_ShouldMatchTheirRequestKind()
    {
        // A query handler written against IRequestHandler directly would dodge the IUnitOfWork rule above.
        var mismatched =
            from handler in ConcreteApplicationTypes()
            from contract in ClosedInterfaces(handler, typeof(IRequestHandler<,>))
            let request = contract.GetGenericArguments()[0]
            let expected = ClosedInterfaces(request, typeof(IQuery<>)).Any() ? typeof(IQueryHandler<,>) : typeof(ICommandHandler<,>)
            where !ClosedInterfaces(handler, expected).Any()
            select handler.Name;

        mismatched.ShouldBeEmpty();
    }

    [Fact]
    public void PagedQueries_ShouldValidatePaging()
    {
        // An instance with every field at its default has Page = 0 and PageSize = 0: both must be rejected,
        // or the query's validator forgot Include(new PagingValidator()) and Skip can overflow.
        var pagedQueries = ConcreteApplicationTypes().Where(type => type.IsAssignableTo(typeof(IPagedRequest))).ToList();

        pagedQueries.ShouldNotBeEmpty();
        foreach (var query in pagedQueries)
        {
            // The query's own validator; PagingValidator also matches IValidator<query> through contravariance.
            var validatorType = ConcreteApplicationTypes()
                .SingleOrDefault(type => type.BaseType == typeof(AbstractValidator<>).MakeGenericType(query));
            validatorType.ShouldNotBeNull($"{query.Name} has no validator.");

            var validator = (IValidator)Activator.CreateInstance(validatorType)!;
            var context = (IValidationContext)Activator.CreateInstance(
                typeof(ValidationContext<>).MakeGenericType(query),
                RuntimeHelpers.GetUninitializedObject(query))!;

            validator.Validate(context).Errors.Select(error => error.PropertyName)
                .ShouldBe([nameof(IPagedRequest.Page), nameof(IPagedRequest.PageSize)], ignoreOrder: true, customMessage: query.Name);
        }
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
