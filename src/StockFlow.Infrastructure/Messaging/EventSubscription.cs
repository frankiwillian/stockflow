using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>One consumer: its own durable queue, bound to one type of event.</summary>
internal sealed record EventSubscription(
    string Queue,
    string EventType,
    Func<IServiceProvider, ReadOnlyMemory<byte>, string?, CancellationToken, Task> DispatchAsync)
{
    public static EventSubscription Create<TEvent, TConsumer>(string queue)
        where TEvent : IIntegrationEvent
        where TConsumer : class, IEventConsumer<TEvent> =>
        new(queue, TEvent.EventType, async (services, body, correlationId, cancellationToken) =>
        {
            var integrationEvent = EventSerializer.Deserialize<TEvent>(body.Span);

            // One scope per attempt, like a request: a retry never sees a dirty DbContext.
            await using var scope = services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<CorrelationContext>().CorrelationId = correlationId;
            await scope.ServiceProvider.GetRequiredService<TConsumer>().ConsumeAsync(integrationEvent, cancellationToken);
        });
}
