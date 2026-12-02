using RabbitMQ.Client;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>Sends messages and waits for the broker to confirm each one.</summary>
internal sealed class RabbitMqSender(RabbitMqConnection connection) : IAsyncDisposable
{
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
    public async Task SendAsync(
        string exchange,
        string routingKey,
        bool mandatory,
        BasicProperties properties,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetChannelAsync(cancellationToken);
            await channel.BasicPublishAsync(exchange, routingKey, mandatory, properties, body, cancellationToken);
        }
        finally
        {
            _lock.Release();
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
        _channel = await current.CreateChannelAsync(WithConfirmations, cancellationToken);

        // The Api may publish before the Worker ever ran, and publishing to a missing exchange fails.
        await RabbitMqTopology.DeclareExchangeAsync(_channel, cancellationToken);
        return _channel;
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
