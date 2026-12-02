using System.Text.Json;
using System.Text.Json.Serialization;
using StockFlow.Application.Common.Events;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>JSON body of the events. Metadata (id, type, correlation id) also travels as AMQP properties.</summary>
internal static class EventSerializer
{
    // Unknown fields are ignored, so a publisher can add one first. Missing or null ones are an error:
    // without this, a broken message would reach the consumer with default values.
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static byte[] Serialize<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent => JsonSerializer.SerializeToUtf8Bytes(integrationEvent, Options);

    /// <exception cref="UnreadableEventException">The body is not a valid event of this type.</exception>
    public static TEvent Deserialize<TEvent>(ReadOnlySpan<byte> body)
        where TEvent : IIntegrationEvent
    {
        try
        {
            return JsonSerializer.Deserialize<TEvent>(body, Options)
                ?? throw new UnreadableEventException($"The body of '{TEvent.EventType}' is null.");
        }
        catch (JsonException exception)
        {
            throw new UnreadableEventException($"The body is not a valid '{TEvent.EventType}'.", exception);
        }
    }
}

/// <summary>The message can never be read, so trying again would not help.</summary>
internal sealed class UnreadableEventException(string message, Exception? innerException = null)
    : Exception(message, innerException);
