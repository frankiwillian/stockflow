using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>
/// A connection opened on first use, and opened again after it is lost. The client's automatic recovery
/// is off: with it, the consumer loop and the client would both try to reconnect.
/// </summary>
/// <param name="configuration">Where the connection string comes from.</param>
/// <param name="name">Name shown in the RabbitMQ management panel.</param>
internal sealed class RabbitMqConnection(IConfiguration configuration, string name) : IAsyncDisposable
{
    public const string ConnectionStringName = "RabbitMQ";

    // Publishing and consuming use separate connections. Under a memory or disk alarm the broker blocks the
    // connections that publish, and the consumers must still be able to acknowledge and empty the queues.
    public const string Publishing = "stockflow-publisher";
    public const string Consuming = "stockflow-consumer";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public async Task<IConnection> GetAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = CreateFactory(configuration);
            factory.AutomaticRecoveryEnabled = false;
            factory.RequestedConnectionTimeout = TimeSpan.FromSeconds(5);
            factory.ClientProvidedName = name;

            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <exception cref="InvalidOperationException">The connection string is not set or is not a valid AMQP address.</exception>
    public static ConnectionFactory CreateFactory(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        if (Uri.TryCreate(connectionString, UriKind.Absolute, out var uri) && uri.Scheme is "amqp" or "amqps")
        {
            try
            {
                return new ConnectionFactory { Uri = uri };
            }
            catch (ArgumentException)
            {
                // Dropped on purpose: the client's message may quote parts of the address.
            }
        }

        throw new InvalidOperationException(
            $"Connection string 'ConnectionStrings:{ConnectionStringName}' is not set or is not a valid amqp:// address. " +
            "Special characters in the password, such as '@' and '/', must be URL-encoded. " +
            "See the 'Connection strings' section of the README to set it with dotnet user-secrets.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _lock.Dispose();
    }
}
