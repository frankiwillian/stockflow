namespace StockFlow.Application.Common;

/// <summary>
/// The correlation id of the current request or message. One per DI scope: the host sets it when the
/// scope starts, and the events saved in that scope carry it on.
/// </summary>
public sealed class CorrelationContext
{
    public string? CorrelationId { get; set; }
}
