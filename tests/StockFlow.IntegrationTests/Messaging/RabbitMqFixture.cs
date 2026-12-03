using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Testcontainers.RabbitMq;

namespace StockFlow.IntegrationTests.Messaging;

/// <summary>A RabbitMQ broker (same image as docker-compose.yml) and helpers to look inside its queues.</summary>
public sealed class RabbitMqFixture : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:4-management").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    // A connection per call: one of the tests drops every open connection.
    private Task<IConnection> ConnectAsync(CancellationToken cancellationToken) =>
        new ConnectionFactory { Uri = new Uri(ConnectionString) }.CreateConnectionAsync(cancellationToken);

    /// <summary>Puts a raw message in a queue, without going through the publisher.</summary>
    public async Task SendRawAsync(string queue, byte[] body, string? tenant, CancellationToken cancellationToken)
    {
        await using var connection = await ConnectAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        var properties = new BasicProperties();
        if (tenant is not null)
        {
            properties.Headers = new Dictionary<string, object?> { ["x-stockflow-tenant"] = tenant };
        }

        await channel.BasicPublishAsync(string.Empty, queue, mandatory: true, properties, body, cancellationToken);
    }

    /// <summary>Waits until a consumer is listening: events published before that have no queue to go to.</summary>
    public async Task WaitForConsumerAsync(string queue, CancellationToken cancellationToken, uint count = 1)
    {
        await using var connection = await ConnectAsync(cancellationToken);
        await WaitForConsumerAsync(connection, queue, cancellationToken, count);
    }

    public static async Task WaitForConsumerAsync(IConnection connection, string queue, CancellationToken cancellationToken, uint count = 1)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline)
        {
            // Asking for a queue that does not exist closes the channel, so each try uses a new one.
            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            try
            {
                if (await channel.ConsumerCountAsync(queue, cancellationToken) >= count)
                {
                    return;
                }
            }
            catch (OperationInterruptedException)
            {
                // Not declared yet.
            }

            await Task.Delay(50, cancellationToken);
        }

        throw new TimeoutException($"No consumer on '{queue}'.");
    }

    /// <summary>Takes one message out of a queue, waiting for it to arrive.</summary>
    public async Task<BasicGetResult> TakeAsync(string queue, CancellationToken cancellationToken)
    {
        await using var connection = await ConnectAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        var deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await channel.BasicGetAsync(queue, autoAck: true, cancellationToken) is { } message)
            {
                return message;
            }

            await Task.Delay(50, cancellationToken);
        }

        throw new TimeoutException($"No message on '{queue}'.");
    }

    public async Task<uint> CountAsync(string queue, CancellationToken cancellationToken)
    {
        await using var connection = await ConnectAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        return await channel.MessageCountAsync(queue, cancellationToken);
    }

    /// <summary>Deletes a queue that clients believe to exist, as someone could do in the management panel.</summary>
    public async Task DeleteQueueAsync(string queue, CancellationToken cancellationToken)
    {
        await using var connection = await ConnectAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeleteAsync(queue, cancellationToken: cancellationToken);
    }

    /// <summary>Drops every client connection of the broker, like a network failure would.</summary>
    public async Task DropConnectionsAsync(CancellationToken cancellationToken)
    {
        var result = await _container.ExecAsync(["rabbitmqctl", "close_all_connections", "test"], cancellationToken);
        result.ExitCode.ShouldBe(0, result.Stderr);
    }
}
