using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>
/// The connection of this process, opened on first use and opened again after it is lost. The client's
/// automatic recovery is off: with it, the consumer loop and the client would both try to reconnect.
/// </summary>
internal sealed class RabbitMqConnection(IConfiguration configuration) : IAsyncDisposable
{
    public const string ConnectionStringName = "RabbitMQ";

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

            var factory = new ConnectionFactory
            {
                Uri = GetUri(configuration),
                AutomaticRecoveryEnabled = false,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
                ClientProvidedName = "stockflow",
            };

            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <exception cref="InvalidOperationException">The connection string is not set or is not an AMQP address.</exception>
    public static Uri GetUri(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);

        // The value is never in the message: it carries the password.
        return Uri.TryCreate(connectionString, UriKind.Absolute, out var uri) && uri.Scheme is "amqp" or "amqps"
            ? uri
            : throw new InvalidOperationException(
                $"Connection string 'ConnectionStrings:{ConnectionStringName}' is not set or is not an amqp:// address. " +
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
