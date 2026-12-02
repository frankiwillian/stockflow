using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>Sends messages and waits for the broker to confirm each one.</summary>
internal sealed class RabbitMqSender(
    [FromKeyedServices(RabbitMqConnection.Publishing)] RabbitMqConnection connection,
    IEnumerable<EventSubscription> subscriptions,
    RabbitMqOptions options) : IAsyncDisposable
{
    // Connecting and declaring every queue takes several round trips, so it has a limit of its own.
    private static readonly TimeSpan SetupTimeout = TimeSpan.FromSeconds(30);

    // A broker under a resource alarm accepts the connection and never confirms.
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);

    private static readonly CreateChannelOptions WithConfirmations =
        new(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);

    // A channel is not safe for concurrent use, so sends take turns.
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IChannel? _channel;

    /// <param name="exchange">Target exchange. Empty sends straight to the queue named by the routing key.</param>
    /// <param name="routingKey">Event type, or queue name.</param>
    /// <param name="mandatory">Fail when no queue receives the message.</param>
    /// <param name="properties">Metadata of the message.</param>
    /// <param name="body">Content of the message.</param>
    /// <param name="cancellationToken">Cancels the wait for the confirmation.</param>
    /// <exception cref="TimeoutException">The broker did not confirm in time. It may have received the message.</exception>
    public async Task SendAsync(
        string exchange,
        string routingKey,
        bool mandatory,
        BasicProperties properties,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SetupTimeout);

        try
        {
            await _lock.WaitAsync(timeout.Token);
            try
            {
                var channel = await GetChannelAsync(timeout.Token);

                // The count starts again: only the confirmation is left.
                timeout.CancelAfter(SendTimeout);
                await channel.BasicPublishAsync(exchange, routingKey, mandatory, properties, body, timeout.Token);
            }
            finally
            {
                _lock.Release();
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("RabbitMQ did not answer in time.", exception);
        }
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }

        var current = await connection.GetAsync(cancellationToken);
        var channel = await current.CreateChannelAsync(WithConfirmations, cancellationToken);
        try
        {
            // An event sent before the queue of its consumer exists is lost, so they are declared first.
            // The broker may also have lost them since the last connection.
            await RabbitMqTopology.DeclareExchangeAsync(channel, cancellationToken);
            foreach (var subscription in subscriptions)
            {
                await RabbitMqTopology.DeclareQueuesAsync(channel, subscription, options.RetryDelays, cancellationToken);
            }
        }
        catch
        {
            await channel.DisposeAsync();
            throw;
        }

        _channel = channel;
        return channel;
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
        }

        _lock.Dispose();
    }
}
