using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application;
using StockFlow.Application.Common.Behaviors;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.UnitTests.Application;

public class DependencyInjectionTests
{
    [Fact]
    public void AddApplication_ShouldRegisterAHandlerForEveryRequest()
    {
        var services = new ServiceCollection().AddApplication();

        var requests = typeof(AssemblyMarker).Assembly.GetTypes()
            .Where(type => type is { IsAbstract: false, IsInterface: false })
            .Select(type => (Type: type, Contract: type.GetInterfaces().SingleOrDefault(IsRequestContract)))
            .Where(request => request.Contract is not null)
            .ToList();

        requests.ShouldNotBeEmpty();
        var missing = requests
            .Where(request => !services.Any(descriptor =>
                descriptor.ServiceType == typeof(IRequestHandler<,>).MakeGenericType(request.Type, request.Contract!.GetGenericArguments()[0])))
            .Select(request => request.Type.Name);
        missing.ShouldBeEmpty();
    }

    [Fact]
    public void AddApplication_ShouldRegisterLoggingThenValidationThenCaching()
    {
        var services = new ServiceCollection().AddApplication();

        services
            .Where(descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(descriptor => descriptor.ImplementationType)
            .ShouldBe([typeof(LoggingBehavior<,>), typeof(ValidationBehavior<,>), typeof(CachingBehavior<,>)]);
    }

    private static bool IsRequestContract(Type contract) =>
        contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IRequest<>);
}
