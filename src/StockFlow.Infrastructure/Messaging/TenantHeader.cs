using System.Text;
using RabbitMQ.Client;

namespace StockFlow.Infrastructure.Messaging;

/// <summary>The company of the event, in a header of the message: there is no access token in a queue.</summary>
internal static class TenantHeader
{
    public const string Name = "x-stockflow-tenant";

    public static string Format(Guid tenantId) => tenantId.ToString();

    /// <summary>The company, or null when there is none or it is not valid.</summary>
    public static Guid? TryRead(IReadOnlyBasicProperties properties) =>
        // The client gives the text of a header as bytes.
        properties.Headers is { } headers && headers.TryGetValue(Name, out var value) && value is byte[] text
            && Guid.TryParse(Encoding.UTF8.GetString(text), out var tenantId) && tenantId != Guid.Empty
            ? tenantId
            : null;
}
