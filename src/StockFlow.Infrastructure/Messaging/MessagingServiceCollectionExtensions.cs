using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Events;

namespace StockFlow.Infrastructure.Messaging;

public static class MessagingServiceCollectionExtensions
{
    /// <summary>Hosts the event consumers in this process. Register each one with AddEventConsumer.</summary>
    public static IServiceCollection AddEventConsumers(this IServiceCollection services) =>
        services.AddHostedService<EventConsumerService>();

    /// <summary>
    /// Publishes the events of the outbox from this process. It creates the queues of the consumers registered
    /// here, so it belongs in the same host as they do.
    /// </summary>
    public static IServiceCollection AddOutboxPublisher(this IServiceCollection services)
    {
        services.TryAddSingleton(new OutboxOptions());
        services.TryAddScoped<OutboxProcessor>();
        return services.AddHostedService<OutboxPublisherService>();
    }

    /// <summary>Delivers every <typeparamref name="TEvent"/> to <typeparamref name="TConsumer"/> through its own queue.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="queue">Stable queue name, unique per consumer. Renaming it leaves the old queue behind, still receiving.</param>
    /// <exception cref="InvalidOperationException">Another consumer already uses the queue.</exception>
    public static IServiceCollection AddEventConsumer<TEvent, TConsumer>(this IServiceCollection services, string queue)
        where TEvent : IIntegrationEvent
        where TConsumer : class, IEventConsumer<TEvent>
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(queue);

        if (services.Any(service => service.ImplementationInstance is EventSubscription other && other.Queue == queue))
        {
            throw new InvalidOperationException($"The queue '{queue}' already has a consumer. Each consumer needs its own.");
        }

        services.TryAddScoped<TConsumer>();
        return services.AddSingleton(EventSubscription.Create<TEvent, TConsumer>(queue));
    }

    /// <summary>For hosts that cannot work without the broker: fail on startup with a clear message.</summary>
    /// <exception cref="InvalidOperationException">The connection string is not set or is not an AMQP address.</exception>
    public static void ValidateRabbitMqConnectionString(this IConfiguration configuration) =>
        RabbitMqConnection.CreateFactory(configuration);

    internal static IServiceCollection AddMessaging(this IServiceCollection services)
    {
        services.TryAddSingleton(new RabbitMqOptions());
        services.AddConnection(RabbitMqConnection.Publishing);
        services.AddConnection(RabbitMqConnection.Consuming);
        services.TryAddSingleton<RabbitMqSender>();
        services.TryAddSingleton<RabbitMqEventPublisher>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<CorrelationContext>();
        services.TryAddScoped<TenantContext>();
        services.TryAddScoped<IEventOutbox, EventOutbox>();
        return services;
    }

    private static void AddConnection(this IServiceCollection services, string name) =>
        services.TryAddKeyedSingleton(name, (provider, _) =>
            new RabbitMqConnection(provider.GetRequiredService<IConfiguration>(), name));
}
