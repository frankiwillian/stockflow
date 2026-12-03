using System.Text;
using RabbitMQ.Client;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>The company of the event, in a header of the message: there is no access token in a queue.</summary>
internal static class TenantHeader
{
    public const string Name = "x-stockflow-tenant";

    public static string Format(Guid tenantId) => tenantId.ToString();

    /// <exception cref="UnreadableEventException">There is no company, or it is not valid. A retry would not help.</exception>
    public static Guid Read(IReadOnlyBasicProperties properties) =>
        // The client gives the text of a header as bytes.
        properties.Headers is { } headers && headers.TryGetValue(Name, out var value) && value is byte[] text
            && Guid.TryParse(Encoding.UTF8.GetString(text), out var tenantId) && tenantId != Guid.Empty
            ? tenantId
            : throw new UnreadableEventException($"The message has no valid company in the '{Name}' header.");
}
