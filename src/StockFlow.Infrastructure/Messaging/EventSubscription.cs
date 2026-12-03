using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>One consumer: its own durable queue, bound to one type of event.</summary>
internal sealed record EventSubscription(
    string Queue,
    string EventType,
    Func<IServiceProvider, ReadOnlyMemory<byte>, Guid, string?, CancellationToken, Task> DispatchAsync)
{
    public static EventSubscription Create<TEvent, TConsumer>(string queue)
        where TEvent : IIntegrationEvent
        where TConsumer : class, IEventConsumer<TEvent> =>
        new(queue, TEvent.EventType, async (services, body, tenantId, correlationId, cancellationToken) =>
        {
            var integrationEvent = EventSerializer.Deserialize<TEvent>(body.Span);

            // One scope per attempt, like a request: a retry never sees a dirty DbContext.
            await using var scope = services.CreateAsyncScope();
            var provider = scope.ServiceProvider;
            provider.GetRequiredService<TenantContext>().Set(tenantId);
            provider.GetRequiredService<CorrelationContext>().CorrelationId = correlationId;

            var context = provider.GetRequiredService<StockFlowDbContext>();
            if (await context.ProcessedMessages.AnyAsync(
                m => m.EventId == integrationEvent.EventId && m.Consumer == queue, cancellationToken))
            {
                return;
            }

            await provider.GetRequiredService<TConsumer>().ConsumeAsync(integrationEvent, cancellationToken);

            // One save for the mark and the consumer's changes: both stay or neither does. If another Worker
            // handled the same event meanwhile, the key fails the save and the retry finds the mark.
            // A stop does not cancel it: the work is done, and would be repeated.
            context.ProcessedMessages.Add(
                new ProcessedMessage(queue, integrationEvent.EventId, provider.GetRequiredService<TimeProvider>().GetUtcNow()));
            await provider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        });
}
