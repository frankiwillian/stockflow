using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Messaging;

internal sealed class EventOutbox(StockFlowDbContext context, TenantContext tenant, CorrelationContext correlation) : IEventOutbox
{
    public void Add<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent =>
        context.OutboxMessages.Add(OutboxMessage.From(integrationEvent, tenant.TenantId, correlation.CorrelationId));
}
