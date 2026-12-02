using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.UnitTests.Application.Messaging;

public class SenderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Send_ShouldInvokeTheRegisteredHandler()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<CallLog>()
            .AddScoped<IRequestHandler<Ping, string>, PingHandler>()
            .BuildServiceProvider();

        var response = await new Sender(provider).SendAsync(new Ping("hello"), Ct);

        response.ShouldBe("pong: hello");
    }

    [Fact]
    public async Task Send_SameRequestTypeTwice_ShouldReuseTheDispatcher()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<CallLog>()
            .AddScoped<IRequestHandler<Ping, string>, PingHandler>()
            .BuildServiceProvider();
        var sender = new Sender(provider);

        (await sender.SendAsync(new Ping("one"), Ct)).ShouldBe("pong: one");
        (await sender.SendAsync(new Ping("two"), Ct)).ShouldBe("pong: two");
    }

    [Fact]
    public async Task Send_TwoRequestTypesWithTheSameResponse_ShouldReachTheirOwnHandlers()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<CallLog>()
            .AddScoped<IRequestHandler<Ping, string>, PingHandler>()
            .AddScoped<IRequestHandler<Echo, string>, EchoHandler>()
            .BuildServiceProvider();
        var sender = new Sender(provider);

        (await sender.SendAsync(new Ping("x"), Ct)).ShouldBe("pong: x");
        (await sender.SendAsync(new Echo("x"), Ct)).ShouldBe("echo: x");
    }

    [Fact]
    public async Task Send_WhenABehaviorDoesNotCallNext_ShouldSkipTheHandler()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<CallLog>()
            .AddScoped<IRequestHandler<Ping, string>, PingHandler>()
            .AddScoped<IPipelineBehavior<Ping, string>, BlockingBehavior>()
            .BuildServiceProvider();

        var response = await new Sender(provider).SendAsync(new Ping("x"), Ct);

        response.ShouldBe("blocked");
        provider.GetRequiredService<CallLog>().Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Send_ShouldRunBehaviorsInRegistrationOrder()
    {
        // Open generics, registered the same way AddApplication registers the real behaviors.
        using var provider = new ServiceCollection()
            .AddSingleton<CallLog>()
            .AddScoped<IRequestHandler<Ping, string>, PingHandler>()
            .AddScoped(typeof(IPipelineBehavior<,>), typeof(OuterBehavior<,>))
            .AddScoped(typeof(IPipelineBehavior<,>), typeof(InnerBehavior<,>))
            .BuildServiceProvider();

        await new Sender(provider).SendAsync(new Ping("x"), Ct);

        provider.GetRequiredService<CallLog>().Calls.ShouldBe(
            ["outer:before", "inner:before", "handler", "inner:after", "outer:after"]);
    }

    [Fact]
    public async Task Send_ShouldPassTheCancellationTokenToTheHandler()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<CallLog>()
            .AddScoped<IRequestHandler<Ping, string>, PingHandler>()
            .BuildServiceProvider();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            () => new Sender(provider).SendAsync(new Ping("x"), cancellation.Token));
    }

    [Fact]
    public async Task Send_WithoutHandler_ShouldThrowInvalidOperationException()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();

        var exception = await Should.ThrowAsync<InvalidOperationException>(
            () => new Sender(provider).SendAsync(new Unhandled(), Ct));

        exception.Message.ShouldContain(nameof(Unhandled));
    }

    public sealed record Ping(string Message) : IRequest<string>;

    public sealed record Echo(string Message) : IRequest<string>;

    public sealed record Unhandled : IRequest<int>;

    public sealed class EchoHandler : IRequestHandler<Echo, string>
    {
        public Task<string> HandleAsync(Echo request, CancellationToken cancellationToken) =>
            Task.FromResult($"echo: {request.Message}");
    }

    public sealed class BlockingBehavior : IPipelineBehavior<Ping, string>
    {
        public Task<string> HandleAsync(Ping request, Func<Task<string>> nextStep, CancellationToken cancellationToken) =>
            Task.FromResult("blocked");
    }

    public sealed class CallLog
    {
        public List<string> Calls { get; } = [];
    }

    public sealed class PingHandler(CallLog log) : IRequestHandler<Ping, string>
    {
        public Task<string> HandleAsync(Ping request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            log.Calls.Add("handler");
            return Task.FromResult($"pong: {request.Message}");
        }
    }

    public sealed class OuterBehavior<TRequest, TResponse>(CallLog log) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public async Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> nextStep, CancellationToken cancellationToken)
        {
            log.Calls.Add("outer:before");
            var response = await nextStep();
            log.Calls.Add("outer:after");
            return response;
        }
    }

    public sealed class InnerBehavior<TRequest, TResponse>(CallLog log) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        public async Task<TResponse> HandleAsync(TRequest request, Func<Task<TResponse>> nextStep, CancellationToken cancellationToken)
        {
            log.Calls.Add("inner:before");
            var response = await nextStep();
            log.Calls.Add("inner:after");
            return response;
        }
    }
}
